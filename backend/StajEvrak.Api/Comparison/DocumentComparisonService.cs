using System.Text.Json;
using StajEvrak.Api.Models;
using StajEvrak.Api.Ocr;
using StajEvrak.Api.Parsing;
using StajEvrak.Api.Services;
using StajEvrak.Api.Validation;

namespace StajEvrak.Api.Comparison;

public record FieldMismatch(string Field, string Label, string? Entered, string? Found, string Source);

// İmza/kaşe/onay bölümlerinin durumu (Doküman 6.4). State: "var", "yok", "bos", "dolu" ya da
// "belirsiz" (belgeden anlaşılamadı: metinli PDF, .doc veya bölüm bulunamadı). Sorun olmasa da raporda gösterilir.
public record SignatureCheck(string Key, string Label, string State);

// Issues: Bölüm 6 kurallarının sonuçları (ValidationEngine).
public record ComparisonReport(string Note, IReadOnlyList<FieldMismatch> Mismatches, IReadOnlyList<ValidationIssue> Issues,
                               IReadOnlyList<SignatureCheck> Signatures);

// Forma girilen bilgiler belgeden okunanla ve veri setindeki kayıtla karşılaştırılır.
// Ardından kurallar çalışır. Uyuşmazlık ya da error seviyesinde kural sonucu yoksa belge admin onayını bekler,
// varsa Hatalı/Eksik olur. Elle giriş yapılmamışsa belge teslime hazır sayılmaz.
public class DocumentComparisonService
{
    public const string SourceDocument = "belge";
    public const string SourceDataset = "veri seti";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Ek16FieldExtractor _extractor;
    private readonly StudentDatasetMatcher _matcher;
    private readonly ValidationEngine _validation;

    public DocumentComparisonService(Ek16FieldExtractor extractor, StudentDatasetMatcher matcher,
                                     ValidationEngine validation)
    {
        _extractor = extractor;
        _matcher = matcher;
        _validation = validation;
    }

    public async Task CompareAndRecordAsync(Document document, ParsedDocument parsed)
    {
        var entered = ReadManualData(document.ManualFormData);
        var fromDocument = _extractor.Extract(parsed);
        var record = await _matcher.FindForUserAsync(document.UserId);
        var fromDataset = record is null ? null : Ek16Fields.FromDataset(record);

        var manualEntered = entered.Count > 0;
        var mismatches = new List<FieldMismatch>();
        foreach (var field in manualEntered ? Ek16Fields.All : [])
        {
            entered.TryGetValue(field.Key, out var value);

            if (fromDocument.TryGetValue(field.Key, out var docValue) && !field.Matches(value, docValue))
                mismatches.Add(new(field.Key, field.Label, field.Display(value), field.Display(docValue), SourceDocument));

            if (fromDataset is not null && !field.Matches(value, fromDataset[field.Key]))
                mismatches.Add(new(field.Key, field.Label, field.Display(value), field.Display(fromDataset[field.Key]), SourceDataset));
        }

        var issues = _validation.Validate(
            new ValidationContext(entered, fromDocument, record, parsed.Ocr, document.UploadedAt));

        var unrecognizedDocument = parsed.IsReadable && fromDocument.Count == 0;
        var isReady = manualEntered && fromDataset is not null && mismatches.Count == 0
                      && !issues.Any(i => i.IsError) && !unrecognizedDocument;
        var note = BuildNote(parsed, fromDocument.Count, fromDataset is not null, manualEntered);
        var report = new ComparisonReport(note, mismatches, issues, BuildSignatureChecks(parsed.Ocr));

        document.StartReview();
        document.RecordComparisonResult(
            JsonSerializer.Serialize(fromDocument, Json), isReady, JsonSerializer.Serialize(report, Json));
    }

    private static IReadOnlyList<SignatureCheck> BuildSignatureChecks(OcrResult? ocr)
    {
        static string Presence(OcrSection? s) => s?.Present switch { true => "var", false => "yok", _ => "belirsiz" };
        static string Emptiness(OcrSection? s) => s?.Empty switch { true => "bos", false => "dolu", _ => "belirsiz" };

        return
        [
            new(OcrResult.IsverenImza, "İşveren imzası", Presence(ocr?.Section(OcrResult.IsverenImza))),
            new(OcrResult.IsverenKase, "İşveren kaşesi", Presence(ocr?.Section(OcrResult.IsverenKase))),
            new(OcrResult.OgrenciOnay, "Öğrenci onay kısmı", Emptiness(ocr?.Section(OcrResult.OgrenciOnay))),
            new(OcrResult.DanismanOnay, "Staj danışmanı onay kısmı", Emptiness(ocr?.Section(OcrResult.DanismanOnay))),
        ];
    }

    private static string BuildNote(ParsedDocument parsed, int fieldsFound, bool datasetFound, bool manualEntered)
    {
        var notes = new List<string>();

        if (!manualEntered)
            notes.Add("Elle girilen bilgiler bekleniyor.");

        if (!datasetFound)
            notes.Add("Test veri setinde e-posta adresinizle eşleşen kayıt bulunamadı.");

        if (!parsed.IsReadable)
            notes.Add($"{parsed.UnreadableReason} Girilen bilgiler sadece veri setiyle karşılaştırıldı; belgeyi admin inceleyecek.");
        else if (fieldsFound == 0)
            notes.Add("Belgede tanınan bir alan bulunamadı; bu belge Ek-16 olmayabilir.");
        else
            notes.Add($"Belgeden {fieldsFound} alan okundu ve karşılaştırıldı.");

        return string.Join(" ", notes);
    }

    private static Dictionary<string, string> ReadManualData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!
                .ToDictionary(kv => kv.Key, kv => kv.Value.ValueKind == JsonValueKind.String
                    ? kv.Value.GetString() ?? string.Empty
                    : kv.Value.ToString());
        }
        catch (JsonException)
        {
            return new();
        }
    }
}
