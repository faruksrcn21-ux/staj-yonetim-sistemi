using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StajEvrak.Api.Parsing;

namespace StajEvrak.Api.Ocr;

public class OcrOptions
{
    public const string SectionName = "Ocr";

    public string BaseUrl { get; set; } = "http://localhost:8000";
    public int TimeoutSeconds { get; set; } = 120;
}

// Ayrı çalışan görüntü işleme API'sine (ocr-service) dosyayı gönderir ve cevabı ParsedDocument'a çevirir.
// Satırlar ve hücreler Word/PDF metniyle aynı biçimde olduğu için Ek16FieldExtractor değişmeden çalışır.
// Servis kapalıysa veya hata verirse uygulama çökmez: belge "okunamadı" olur ve admin inceler.
public class OcrServiceClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly ILogger<OcrServiceClient> _logger;

    public OcrServiceClient(HttpClient http, IOptions<OcrOptions> options, ILogger<OcrServiceClient> logger)
    {
        _http = http;
        _http.BaseAddress = new Uri(options.Value.BaseUrl);
        _http.Timeout = TimeSpan.FromSeconds(options.Value.TimeoutSeconds);
        _logger = logger;
    }

    // Parser arayüzü senkron olduğu için HttpClient'ın senkron Send metodu kullanılır.
    public ParsedDocument Analyze(string filePath)
    {
        OcrResponse? response;
        try
        {
            using var content = new MultipartFormDataContent();
            // Dosya belleğe okunup hemen kapatılır: OCR sürerken (10-20 sn) açık kalırsa öğrenci
            // bu arada yeniden yüklediğinde eski dosya silinemez.
            using var file = new ByteArrayContent(File.ReadAllBytes(filePath));
            file.Headers.ContentType = new MediaTypeHeaderValue(ContentTypeOf(filePath));
            content.Add(file, "file", Path.GetFileName(filePath));

            using var request = new HttpRequestMessage(HttpMethod.Post, "analyze") { Content = content };
            using var reply = _http.Send(request);
            if (!reply.IsSuccessStatusCode)
            {
                _logger.LogWarning("OCR servisi {Status} döndü.", (int)reply.StatusCode);
                return ParsedDocument.NotReadable("Görüntü işleme servisi belgeyi okuyamadı; belgeyi admin inceleyecek.");
            }

            using var stream = reply.Content.ReadAsStream();
            response = JsonSerializer.Deserialize<OcrResponse>(stream, Json);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or IOException)
        {
            _logger.LogWarning(ex, "OCR servisine ulaşılamadı: {BaseUrl}", _http.BaseAddress);
            return ParsedDocument.NotReadable("Görüntü işleme servisine ulaşılamadı; belgeyi admin inceleyecek.");
        }

        if (response is null || !response.Readable)
            return ParsedDocument.NotReadable(response?.Reason ?? "Görüntüde okunabilir yazı bulunamadı.");

        var cells = (response.Cells ?? []).Select(c => new TextCell(c.Text, c.X, c.Y));
        var ocr = new OcrResult(response.Sections, response.Checkboxes);
        return ParsedDocument.Readable(response.Lines ?? [], cells: cells, ocr: ocr);
    }

    private static string ContentTypeOf(string filePath) => Path.GetExtension(filePath).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        _ => "image/jpeg",
    };

    // Servisin cevabı (plan belgesi 5.2)
    private sealed record OcrResponse(
        bool Readable,
        string? Reason,
        List<string>? Lines,
        List<OcrCell>? Cells,
        Dictionary<string, OcrSection>? Sections,
        Dictionary<string, string?>? Checkboxes);

    private sealed record OcrCell(string Text, double X, double Y);
}
