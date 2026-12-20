using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StajEvrak.Api.Data;

namespace StajEvrak.Api.Ek17;

// Ek-17 iş kurallarını (seçim, varlık, statü, bölüm/yıl tutarlılığı, 17 satır sınırı) yürütür
// ve dosyayı IEk17Generator üzerinden üretir.
public class Ek17Service
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    private readonly AppDbContext _db;
    private readonly Ek17RowMapper _mapper;
    private readonly IEk17Generator _generator;

    public Ek17Service(AppDbContext db, Ek17RowMapper mapper, IEk17Generator generator)
    {
        _db = db;
        _mapper = mapper;
        _generator = generator;
    }

    public async Task<Ek17GenerationResult> GenerateAsync(
        IReadOnlyList<int>? documentIds,
        CancellationToken cancellationToken = default)
    {
        if (documentIds is null || documentIds.Count == 0)
            return Ek17GenerationResult.BadRequest("En az bir belge seçilmelidir.");

        var orderedIds = documentIds.Distinct().ToList();

        if (orderedIds.Count > _generator.MaxRowCount)
            return Ek17GenerationResult.Conflict(
                $"Ek-17 şablonu en fazla {_generator.MaxRowCount} belge destekler; {orderedIds.Count} belge seçildi.");

        var documents = await _db.Documents
            .AsNoTracking()
            .Where(d => orderedIds.Contains(d.Id))
            .ToListAsync(cancellationToken);

        var documentsById = documents.ToDictionary(d => d.Id);
        var missingIds = orderedIds.Where(id => !documentsById.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
            return Ek17GenerationResult.NotFound(
                $"Belge bulunamadı: {string.Join(", ", missingIds.Select(id => $"#{id}"))}.");

        var orderedDocuments = orderedIds.Select(id => documentsById[id]).ToList();

        var notCompleted = orderedDocuments.Where(d => !d.IsCompleted).ToList();
        if (notCompleted.Count > 0)
        {
            var details = string.Join(", ", notCompleted.Select(d => $"#{d.Id} ({d.FileName} - {d.Status})"));
            return Ek17GenerationResult.Conflict(
                $"Ek-17 yalnızca \"Tamamlandı\" statüsündeki belgelerle oluşturulabilir. Uygun olmayan belge(ler): {details}.");
        }

        var rows = orderedDocuments.Select(_mapper.Map).ToList();

        if (!AllMatchTurkish(rows.Select(r => r.Department)))
            return Ek17GenerationResult.Conflict(
                "Seçili belgeler farklı bölümlere ait. Ek-17 listesi tek bir bölüm için oluşturulabilir.");

        if (!AllMatchTurkish(rows.Select(r => r.AcademicYear)))
            return Ek17GenerationResult.Conflict(
                "Seçili belgeler farklı öğretim yıllarına ait. Ek-17 listesi tek bir öğretim yılı için oluşturulabilir.");

        var fileBytes = _generator.Generate(rows);
        return Ek17GenerationResult.Success(fileBytes, _generator.ContentType, _generator.FileName);
    }

    private static bool AllMatchTurkish(IEnumerable<string> values)
    {
        string? baseline = null;
        foreach (var value in values)
        {
            var normalized = value.Trim().ToUpper(Turkish);
            if (baseline is null)
            {
                baseline = normalized;
                continue;
            }

            if (!string.Equals(baseline, normalized, StringComparison.Ordinal))
                return false;
        }

        return true;
    }
}
