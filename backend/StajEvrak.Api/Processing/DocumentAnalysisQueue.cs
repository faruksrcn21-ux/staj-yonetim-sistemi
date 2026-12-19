using System.Threading.Channels;

namespace StajEvrak.Api.Processing;

// Analiz bekleyen belgelerin sırası. Yükleme belgeyi buraya bırakıp hemen döner;
// DocumentAnalysisWorker sıradakini arka planda okur ve karşılaştırır (doküman 4.5).
public class DocumentAnalysisQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();

    public void Enqueue(int documentId) => _channel.Writer.TryWrite(documentId);

    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken stoppingToken) =>
        _channel.Reader.ReadAllAsync(stoppingToken);
}
