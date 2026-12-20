using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Parsing;

// Metin parçası ve konumu (X soldan sağa, Y yukarıdan aşağıya artar).
public sealed record TextCell(string Text, double X, double Y);

// Belgeden okunan ham içerik; oluşturulduktan sonra değiştirilemez.
// TableRows sadece Word'de dolu. Okunamayan belgede IsReadable false olur.
// Ocr, OCR ile okunan (görsel/taranmış) belgede ve Word (.docx) belgede dolu: imza, kaşe, onay bölümleri
// (işaret kutuları yalnız OCR'da). Metinli PDF ve .doc belgede boştur.
public sealed class ParsedDocument
{
    public bool IsReadable { get; }
    public string? UnreadableReason { get; }
    public IReadOnlyList<string> Lines { get; }
    public IReadOnlyList<IReadOnlyList<string>> TableRows { get; }
    public IReadOnlyList<TextCell> Cells { get; }
    public OcrResult? Ocr { get; }

    private ParsedDocument(bool isReadable, string? reason, IReadOnlyList<string> lines,
        IReadOnlyList<IReadOnlyList<string>> tableRows, IReadOnlyList<TextCell> cells, OcrResult? ocr)
    {
        IsReadable = isReadable;
        UnreadableReason = reason;
        Lines = lines;
        TableRows = tableRows;
        Cells = cells;
        Ocr = ocr;
    }

    public static ParsedDocument Readable(
        IEnumerable<string> lines, IEnumerable<IReadOnlyList<string>>? tableRows = null,
        IEnumerable<TextCell>? cells = null, OcrResult? ocr = null)
    {
        var cleanLines = lines.Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        var rows = tableRows?.ToList() ?? new List<IReadOnlyList<string>>();
        var cleanCells = cells?.Where(c => c.Text.Trim().Length > 0).ToList() ?? new List<TextCell>();
        return new ParsedDocument(true, null, cleanLines, rows, cleanCells, ocr);
    }

    public static ParsedDocument NotReadable(string reason) =>
        new(false, reason, Array.Empty<string>(), Array.Empty<IReadOnlyList<string>>(), Array.Empty<TextCell>(), null);
}
