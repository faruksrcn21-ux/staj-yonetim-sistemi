namespace StajEvrak.Api.Processing;

// Arka planda sürekli çalışan işçi: sıradaki belgeyi alıp DocumentAnalyzer ile analiz eder.
// Bir belgede çıkan hata diğerlerini durdurmaz; belge Yüklendi'de kalır ve loglanır.
public class DocumentAnalysisWorker : BackgroundService
{
    private readonly DocumentAnalysisQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DocumentAnalysisWorker> _logger;

    public DocumentAnalysisWorker(DocumentAnalysisQueue queue, IServiceScopeFactory scopes,
                                  ILogger<DocumentAnalysisWorker> logger)
    {
        _queue = queue;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingAsync();

        await foreach (var documentId in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                // Her belge kendi kapsamında (scope) işlenir: veritabanı bağlantısı belge başına açılıp kapanır.
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DocumentAnalyzer>().AnalyzeAsync(documentId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Belge {Id} analiz edilemedi", documentId);
            }
        }
    }

    private async Task RequeuePendingAsync()
    {
        try
        {
            using var scope = _scopes.CreateScope();
            foreach (var id in await scope.ServiceProvider.GetRequiredService<DocumentAnalyzer>().PendingAsync())
                _queue.Enqueue(id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bekleyen belgeler sıraya alınamadı");
        }
    }
}
