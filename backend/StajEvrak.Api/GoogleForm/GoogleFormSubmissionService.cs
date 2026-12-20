using Microsoft.EntityFrameworkCore;
using StajEvrak.Api.Data;
using StajEvrak.Api.Models;

namespace StajEvrak.Api.GoogleForm;

// Google Form gönderim orkestrasyonu: öğrencinin formunu okur, soruları eşleştirir, yanıtı gönderir ve belgeye işler.
public class GoogleFormSubmissionService : IGoogleFormSubmitter
{
    private readonly AppDbContext _db;
    private readonly IGoogleFormClient _client;
    private readonly GoogleFormAnswerMatcher _matcher;
    private readonly ILogger<GoogleFormSubmissionService> _logger;

    public GoogleFormSubmissionService(
        AppDbContext db,
        IGoogleFormClient client,
        GoogleFormAnswerMatcher matcher,
        ILogger<GoogleFormSubmissionService> logger)
    {
        _db = db;
        _client = client;
        _matcher = matcher;
        _logger = logger;
    }

    public async Task TrySubmitAfterApprovalAsync(Document document, CancellationToken cancellationToken = default)
    {
        try
        {
            var formUrl = await GetStudentFormUrlAsync(document, cancellationToken);
            if (string.IsNullOrWhiteSpace(formUrl))
                return; // Adres yoksa googleFormStatus "yok" olarak kalır.

            await ExecuteSubmissionAsync(document, formUrl, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Google Form hatası belge onayını ASLA bozmamalıdır.
            _logger.LogError(ex, "Belge #{DocumentId} için Google Form otomatik gönderiminde beklenmeyen hata.", document.Id);
            try
            {
                document.MarkGoogleFormFailed("Google Form gönderimi sırasında beklenmeyen bir hata oluştu.");
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception saveEx)
            {
                _logger.LogError(saveEx, "Belge #{DocumentId} Google Form hata durumu kaydedilemedi.", document.Id);
            }
        }
    }

    public async Task<GoogleFormResendResult> ResendAsync(int documentId, CancellationToken cancellationToken = default)
    {
        var document = await _db.Documents
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken);

        if (document is null)
            return GoogleFormResendResult.NotFound("Belge bulunamadı.");

        if (!document.IsCompleted)
            return GoogleFormResendResult.Conflict(
                $"Google Form gönderimi yalnızca \"Tamamlandı\" statüsündeki belgeler için yapılabilir (mevcut statü: {document.Status}).");

        var formUrl = await GetStudentFormUrlAsync(document, cancellationToken);
        if (string.IsNullOrWhiteSpace(formUrl))
            return GoogleFormResendResult.BadRequest("Öğrencinin kayıtlı Google Form adresi yok.");

        try
        {
            await ExecuteSubmissionAsync(document, formUrl, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Belge #{DocumentId} için Google Form tekrar gönderiminde beklenmeyen hata.", document.Id);
            document.MarkGoogleFormFailed("Google Form gönderimi sırasında beklenmeyen bir hata oluştu.");
        }

        await _db.SaveChangesAsync(cancellationToken);
        return GoogleFormResendResult.Success(document);
    }

    private async Task ExecuteSubmissionAsync(Document document, string formUrl, CancellationToken cancellationToken)
    {
        var fetch = await _client.FetchFormAsync(formUrl, cancellationToken);
        if (!fetch.IsSuccess)
        {
            document.MarkGoogleFormFailed(fetch.Message ?? GoogleFormUrlValidator.UnreachableMessage);
            return;
        }

        var match = _matcher.Match(document, fetch.Form!);
        if (!match.IsSuccess)
        {
            document.MarkGoogleFormFailed($"Zorunlu soru doldurulamadı: {match.MissingRequiredQuestionTitle}");
            return;
        }

        if (match.Answers.Count == 0)
        {
            document.MarkGoogleFormFailed("Formda eşleşen bir soru bulunamadı.");
            return;
        }

        var submit = await _client.SubmitAsync(fetch.Form!, match.Answers, cancellationToken);
        if (submit.IsSuccess)
        {
            document.MarkGoogleFormSent();
            _logger.LogInformation(
                "Belge #{DocumentId} Google Form'a gönderildi ({Count} soru dolduruldu).",
                document.Id, match.Answers.Count);
        }
        else
        {
            document.MarkGoogleFormFailed(submit.ErrorMessage ?? "Google Form'a gönderilemedi.");
        }
    }

    private async Task<string?> GetStudentFormUrlAsync(Document document, CancellationToken cancellationToken)
    {
        if (document.User is Student loadedStudent)
            return loadedStudent.GoogleFormUrl;

        var student = await _db.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == document.UserId, cancellationToken);

        return student?.GoogleFormUrl;
    }
}
