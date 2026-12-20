using Microsoft.EntityFrameworkCore;
using StajEvrak.Api.Data;

namespace StajEvrak.Api.GoogleForm;

// Öğrencinin kayıtlı Google Form adresini okuma, doğrulayarak kaydetme ve silme servisi.
public class GoogleFormUrlService
{
    private readonly AppDbContext _db;
    private readonly IGoogleFormClient _client;

    public GoogleFormUrlService(AppDbContext db, IGoogleFormClient client)
    {
        _db = db;
        _client = client;
    }

    public async Task<GoogleFormUrlOperationResult> GetAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var student = await _db.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
            return GoogleFormUrlOperationResult.NotFound("Öğrenci kaydı bulunamadı.");

        return GoogleFormUrlOperationResult.Success(student.GoogleFormUrl);
    }

    public async Task<GoogleFormUrlOperationResult> UpdateAsync(
        int studentId,
        string? rawUrl,
        CancellationToken cancellationToken = default)
    {
        var student = await _db.Students
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
            return GoogleFormUrlOperationResult.NotFound("Öğrenci kaydı bulunamadı.");

        // Boş veya yalnızca boşluk gönderilirse kayıtlı adres silinir.
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            student.SetGoogleFormUrl(null);
            await _db.SaveChangesAsync(cancellationToken);
            return GoogleFormUrlOperationResult.Success(null);
        }

        var trimmed = rawUrl.Trim();
        var fetch = await _client.FetchFormAsync(trimmed, cancellationToken);
        if (!fetch.IsSuccess)
            return GoogleFormUrlOperationResult.BadRequest(fetch.Message ?? GoogleFormUrlValidator.InvalidUrlMessage);

        student.SetGoogleFormUrl(trimmed);
        await _db.SaveChangesAsync(cancellationToken);
        return GoogleFormUrlOperationResult.Success(student.GoogleFormUrl);
    }
}
