namespace StajEvrak.Api.Ocr;

// Bir bölümün durumu: imza/kaşe için Present, onay bölümleri için Empty dolu gelir.
public sealed record OcrSection(bool? Present = null, bool? Empty = null, double? Confidence = null);

// OCR servisinin metin dışında bulduğu bilgiler: imza, kaşe, onay bölümleri ve işaret kutuları.
// Metnin kendisi ParsedDocument.Lines / Cells içindedir. Word (.docx) okuyucusu da imza/kaşe ve onay
// bölümlerini bu nesneyle verir (işaret kutuları boş); metinli PDF ve .doc belgede bu nesne yoktur.
public sealed class OcrResult
{
    public const string IsverenImza = "isverenImza";
    public const string IsverenKase = "isverenKase";
    public const string OgrenciOnay = "ogrenciOnay";
    public const string DanismanOnay = "danismanOnay";

    public IReadOnlyDictionary<string, OcrSection> Sections { get; }

    // Anahtarlar Ek16Keys ile aynı: saglikYardimi ("1"-"6"), yurtdisi, haftaSonuCalisiliyor, ucretAliyor ("E"/"H").
    // Bulunamayan işaret null'dır.
    public IReadOnlyDictionary<string, string?> Checkboxes { get; }

    public OcrResult(IReadOnlyDictionary<string, OcrSection>? sections,
                     IReadOnlyDictionary<string, string?>? checkboxes)
    {
        Sections = sections ?? new Dictionary<string, OcrSection>();
        Checkboxes = checkboxes ?? new Dictionary<string, string?>();
    }

    // Bölüm hiç bulunamadıysa null döner; kural bunu "kontrol edilemedi" olarak ele alır.
    public OcrSection? Section(string key) => Sections.TryGetValue(key, out var s) ? s : null;

    public string? Checkbox(string key) => Checkboxes.TryGetValue(key, out var v) ? v : null;
}
