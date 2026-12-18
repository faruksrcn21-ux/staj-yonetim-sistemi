using StajEvrak.Api.Parsing.Legacy;

namespace StajEvrak.Api.Parsing;

// Eski .doc (Word 97-2003) ikili biçimi. Çıktı DocxDocumentParser ile aynı düzendedir:
// paragraflar ve tablo hücreleri, X = tablo ızgarasındaki sütun sırası, Y = satır sırası.
// Böylece Ek-16 alanları docx'tekiyle aynı kodla çıkarılır.
public class LegacyWordDocumentParser : DocumentParserBase
{
    private const double ColumnStep = 100;
    private const double RowStep = 100;

    // Bu kadar yakın hücre kenarları (twip) aynı ızgara çizgisi sayılır.
    private const int EdgeTolerance = 20;

    protected override IReadOnlyCollection<string> SupportedExtensions { get; } = new[] { ".doc" };

    protected override ParsedDocument ReadContent(string filePath)
    {
        IReadOnlyList<WordParagraph> paragraphs;
        try
        {
            paragraphs = WordBinaryText.Read(CompoundFile.Open(filePath));
        }
        catch (NotSupportedException ex)
        {
            return ParsedDocument.NotReadable($"Bu .doc okunamıyor: {ex.Message} Belgeyi .docx olarak kaydedip yükleyebilirsiniz.");
        }

        var builder = new Builder();
        foreach (var paragraph in paragraphs)
            builder.Add(paragraph);
        return builder.Finish();
    }

    private sealed class Builder
    {
        private readonly List<string> _lines = new();
        private readonly List<IReadOnlyList<string>> _tableRows = new();
        private readonly List<TextCell> _cells = new();
        private int _rowIndex;

        // Açık tablo: satırlar ve her satırın hücre kenarları; tablo bitince ızgaraya oturtulur.
        private readonly List<(List<string> Texts, IReadOnlyList<short> Edges)> _table = new();
        private List<string> _row = new();
        private readonly List<string> _cellParagraphs = new();

        public void Add(WordParagraph paragraph)
        {
            if (!paragraph.InTable)
            {
                FlushTable();
                _lines.Add(paragraph.Text);
                _cells.Add(new TextCell(paragraph.Text, 0, _rowIndex++ * RowStep));
                return;
            }

            if (paragraph.RowEnd)
            {
                _table.Add((_row, paragraph.CellEdges));
                _row = new List<string>();
                _cellParagraphs.Clear();
                return;
            }

            _cellParagraphs.Add(paragraph.Text.Trim());
            if (paragraph.CellEnd)
            {
                _row.Add(string.Join("\n", _cellParagraphs.Where(t => t.Length > 0)));
                _cellParagraphs.Clear();
            }
        }

        public ParsedDocument Finish()
        {
            FlushTable();
            return ParsedDocument.Readable(_lines, _tableRows, _cells);
        }

        private void FlushTable()
        {
            if (_table.Count == 0)
                return;

            var grid = Grid(_table.SelectMany(r => r.Edges));
            foreach (var (texts, edges) in _table)
            {
                // Kenar sayısı hücre sayısından bir fazlaysa birleştirilmiş hücreler doğru sütuna oturur.
                var aligned = edges.Count == texts.Count + 1;
                for (var i = 0; i < texts.Count; i++)
                {
                    var column = aligned ? GridIndex(grid, edges[i]) : i;
                    _cells.Add(new TextCell(texts[i].Replace('\n', ' '), column * ColumnStep, _rowIndex * RowStep));
                    _lines.AddRange(texts[i].Split('\n'));
                }
                _tableRows.Add(texts);
                _rowIndex++;
            }
            _table.Clear();
        }

        private static List<int> Grid(IEnumerable<short> edges)
        {
            var grid = new List<int>();
            foreach (var edge in edges.Select(e => (int)e).Distinct().Order())
                if (grid.Count == 0 || edge - grid[^1] > EdgeTolerance)
                    grid.Add(edge);
            return grid;
        }

        private static int GridIndex(List<int> grid, int edge)
        {
            var best = 0;
            for (var i = 1; i < grid.Count; i++)
                if (Math.Abs(grid[i] - edge) < Math.Abs(grid[best] - edge))
                    best = i;
            return best;
        }
    }
}
