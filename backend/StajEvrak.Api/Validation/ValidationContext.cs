using StajEvrak.Api.Models;
using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Validation;

// Bir kuralın ihtiyaç duyabileceği her şey. Anahtarlar Ek16Keys'tedir.
public sealed record ValidationContext(
    IReadOnlyDictionary<string, string> Entered,       // öğrencinin elle girdiği
    IReadOnlyDictionary<string, string> FromDocument,  // belgeden okunan (aynı anahtarlar)
    AdminTestDataset? Dataset,                         // veri setindeki kayıt, yoksa null
    OcrResult? Ocr,                                    // sadece görsel/taranmış belgede dolu
    DateTime UploadedAt)
{
    // Önce elle girilen değer, yoksa belgeden okunan kullanılır; ikisi de yoksa null.
    public string? Value(string key)
    {
        if (Entered.TryGetValue(key, out var entered) && !string.IsNullOrWhiteSpace(entered))
            return entered.Trim();
        if (FromDocument.TryGetValue(key, out var found) && !string.IsNullOrWhiteSpace(found))
            return found.Trim();
        return null;
    }
}
