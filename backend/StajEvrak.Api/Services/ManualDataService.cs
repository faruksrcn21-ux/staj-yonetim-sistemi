using System.Text.Json;
using StajEvrak.Api.Models;
using StajEvrak.Api.Processing;
using StajEvrak.Api.Repositories;

namespace StajEvrak.Api.Services;

// Sonuç üç durumdan biri: güncellendi, bilgi geçersiz veya yetki yok.
public sealed record ManualDataResult(
    Document? Document, string? InvalidMessage, DocumentOperationResult? AccessDenied)
{
    public static ManualDataResult Success(Document d) => new(d, null, null);
    public static ManualDataResult Invalid(string message) => new(null, message, null);
    public static ManualDataResult Denied(DocumentOperationResult access) => new(null, null, access);
}

// Elle girilen bilgileri yüklemeden sonra kaydeder (doküman 4.3 / sözleşme 6.2).
// Yetki ve "Tamamlandı" kuralı DocumentService.CheckAccessAsync'ten gelir; statü sıfırlama Document'ta,
// karşılaştırma ve kurallar arka planda DocumentAnalysisWorker'da yeniden çalışır.
public class ManualDataService
{
    private readonly DocumentService _documents;
    private readonly IDocumentRepository _repository;
    private readonly DocumentAnalysisQueue _analysis;

    public ManualDataService(DocumentService documents, IDocumentRepository repository, DocumentAnalysisQueue analysis)
    {
        _documents = documents;
        _repository = repository;
        _analysis = analysis;
    }

    public async Task<ManualDataResult> UpdateAsync(int documentId, int userId, string? manualFormData)
    {
        var access = await _documents.CheckAccessAsync(documentId, userId, modify: true);
        if (access.Status != DocumentOperationStatus.Success)
            return ManualDataResult.Denied(access);

        var error = Validate(manualFormData);
        if (error is not null)
            return ManualDataResult.Invalid(error);

        var document = access.Document!;
        document.UpdateManualFormData(manualFormData!.Trim());
        await _repository.SaveChangesAsync();

        _analysis.Enqueue(document.Id);
        return ManualDataResult.Success(document);
    }

    // Bilgiler boş olmayan, geçerli bir JSON nesnesi olmalı.
    private static string? Validate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return "Elle girilen bilgiler boş olamaz.";

        try
        {
            using var parsed = JsonDocument.Parse(json);
            return parsed.RootElement.ValueKind == JsonValueKind.Object
                ? null
                : "Bilgiler bir JSON nesnesi olmalı.";
        }
        catch (JsonException)
        {
            return "Bilgiler geçerli bir JSON metni olmalı.";
        }
    }
}