using Microsoft.EntityFrameworkCore;
using StajEvrak.Api.Comparison;
using StajEvrak.Api.Data;
using StajEvrak.Api.Models;
using StajEvrak.Api.Parsing;

namespace StajEvrak.Api.Processing;

// Tek bir belgenin analizi: dosyayı oku (gerekirse OCR) → karşılaştır ve kuralları çalıştır → kaydet.
// Belge Yüklendi'den İnceleniyor ya da Hatalı/Eksik statüsüne geçer.
public class DocumentAnalyzer
{
    private readonly AppDbContext _db;
    private readonly DocumentParserFactory _parsers;
    private readonly DocumentComparisonService _comparison;
    private readonly ILogger<DocumentAnalyzer> _logger;

    public DocumentAnalyzer(AppDbContext db, DocumentParserFactory parsers,
                            DocumentComparisonService comparison, ILogger<DocumentAnalyzer> logger)
    {
        _db = db;
        _parsers = parsers;
        _comparison = comparison;
        _logger = logger;
    }

    public async Task AnalyzeAsync(int documentId)
    {
        var document = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId);
        // Bu arada silinmiş, admin tarafından incelemeye alınmış ya da zaten analiz edilmiş olabilir.
        if (document is null || document.Status != DocumentStatus.Yuklendi)
            return;

        var filePath = document.FilePath;
        // Çok biçimlilik: hangi parser seçilirse seçilsin burada sadece Parse() çağrılır.
        var parsed = _parsers.Select(document.FileExtension).Parse(filePath);

        // OCR sürerken öğrenci dosyayı değiştirdiyse bu sonuç eskidir; yeni dosya ayrıca sıraya girdi.
        await _db.Entry(document).ReloadAsync();
        if (document.Status != DocumentStatus.Yuklendi || document.FilePath != filePath)
            return;

        await _comparison.CompareAndRecordAsync(document, parsed);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Belge {Id} analiz edildi: {Status}", document.Id, document.Status);
    }

    // Sunucu kapanırken sırada kalan belgeler açılışta yeniden sıraya alınır.
    public Task<List<int>> PendingAsync() =>
        _db.Documents.Where(d => d.Status == DocumentStatus.Yuklendi).Select(d => d.Id).ToListAsync();
}
