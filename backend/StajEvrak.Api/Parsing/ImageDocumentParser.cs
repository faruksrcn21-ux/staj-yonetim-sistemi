using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Parsing;

// Fotoğraf veya taranmış görüntü: metin, ayrı çalışan görüntü işleme API'si (OCR) ile okunur.
public class ImageDocumentParser : DocumentParserBase
{
    private readonly OcrServiceClient _ocr;

    public ImageDocumentParser(OcrServiceClient ocr) => _ocr = ocr;

    protected override IReadOnlyCollection<string> SupportedExtensions { get; } =
        new[] { ".jpeg", ".jpg", ".png" };

    protected override ParsedDocument ReadContent(string filePath) => _ocr.Analyze(filePath);
}
