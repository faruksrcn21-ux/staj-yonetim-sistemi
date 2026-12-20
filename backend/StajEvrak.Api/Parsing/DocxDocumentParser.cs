using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StajEvrak.Api.Comparison;
using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Parsing;

// Ek-16 tablo tabanlı olduğu için hem satırlar hem tablo hücreleri okunur.
// İşaretli onay kutusu metinde ☒, boş olan ☐ olarak gelir.
// Hücrelere PDF'tekine benzer konum verilir: X = sütun sırası, Y = satır sırası.
// İmza/kaşe ve onay kısımları da okunur (doküman 6.4): işveren tablosunda resim (kaşe/imza) var mı,
// öğrenci ve danışman onay hücrelerinde şablon dışında yazı ya da resim var mı.
public class DocxDocumentParser : DocumentParserBase
{
    private const double ColumnStep = 100;
    private const double RowStep = 100;

    protected override IReadOnlyCollection<string> SupportedExtensions { get; } = new[] { ".docx" };

    protected override ParsedDocument ReadContent(string filePath)
    {
        using var word = WordprocessingDocument.Open(filePath, false);
        var body = word.MainDocumentPart?.Document?.Body;
        if (body is null)
            return ParsedDocument.NotReadable("Word belgesinin içeriği bulunamadı.");

        var lines = new List<string>();
        var tableRows = new List<IReadOnlyList<string>>();
        var cells = new List<TextCell>();
        var rowIndex = 0;
        var sections = new Dictionary<string, OcrSection>();

        foreach (var element in body.Elements())
        {
            switch (element)
            {
                case Paragraph paragraph:
                    var line = ParagraphText(paragraph);
                    lines.Add(line);
                    cells.Add(new TextCell(line, 0, rowIndex++ * RowStep));
                    break;

                case Table table:
                    ReadSignatureSections(table, sections);
                    foreach (var row in table.Elements<TableRow>())
                    {
                        var texts = new List<string>();
                        var column = 0;
                        foreach (var cell in row.Elements<TableCell>())
                        {
                            var text = CellText(cell);
                            texts.Add(text);
                            lines.AddRange(text.Split('\n'));
                            cells.Add(new TextCell(text.Replace('\n', ' '), column * ColumnStep, rowIndex * RowStep));

                            // Birleştirilmiş hücre birden fazla sütun kaplar.
                            column += cell.TableCellProperties?.GridSpan?.Val?.Value ?? 1;
                        }
                        tableRows.Add(texts);
                        rowIndex++;
                    }
                    break;
            }
        }

        // Bölümler bulunamadıysa (Ek-16 şablonu değilse) Ocr boş kalır; kurallar "admin kontrol etmeli" uyarısı verir.
        var signatures = sections.Count > 0 ? new OcrResult(sections, null) : null;
        return ParsedDocument.Readable(lines, tableRows, cells, signatures);
    }

    // Onay hücresindeki şablon yazıları: beyan cümlesi ve "Adı: / Soyadı: / Tarih: / İmza:" etiketleri.
    private static readonly Regex ApprovalLabels = new(@"\b(adi|soyadi|tarih|imza)\b", RegexOptions.Compiled);
    private const string StudentStatement = "belge uzerindeki bilgilerin dogru";

    private static void ReadSignatureSections(Table table, Dictionary<string, OcrSection> sections)
    {
        var text = Ek16Field.Simplify(table.InnerText);

        // İşveren tablosu: "İmza / Kaşe" hücresi burada. Kaşe ve imza Word'e resim olarak eklenir.
        if (text.Contains("imza kase") && !sections.ContainsKey(OcrResult.IsverenKase))
        {
            var hasImage = HasImage(table);
            sections[OcrResult.IsverenImza] = new OcrSection(Present: hasImage);
            sections[OcrResult.IsverenKase] = new OcrSection(Present: hasImage);
            return;
        }

        // Onay tablosu: 1. hücre öğrenci onayı (beyan cümlesi), 2. hücre staj danışmanı onayı.
        if (text.Contains(StudentStatement))
        {
            var cellsOfRow = table.Descendants<TableCell>().ToList();
            if (cellsOfRow.Count < 2) return;
            sections[OcrResult.OgrenciOnay] = new OcrSection(Empty: IsApprovalEmpty(cellsOfRow[0]));
            sections[OcrResult.DanismanOnay] = new OcrSection(Empty: IsApprovalEmpty(cellsOfRow[1]));
        }
    }

    // Şablon yazıları çıkarıldıktan sonra harf/rakam kalmıyorsa ve resim yoksa hücre boştur.
    private static bool IsApprovalEmpty(TableCell cell)
    {
        if (HasImage(cell)) return false;
        var rest = cell.Elements<Paragraph>()
            .Select(p => Ek16Field.Simplify(ParagraphText(p)))
            .Where(t => !t.StartsWith(StudentStatement))
            .Select(t => ApprovalLabels.Replace(t, " "));
        return rest.All(string.IsNullOrWhiteSpace);
    }

    private static bool HasImage(DocumentFormat.OpenXml.OpenXmlElement element) =>
        element.Descendants<Drawing>().Any() || element.Descendants<Picture>().Any();

    private static string CellText(TableCell cell) =>
        string.Join("\n", cell.Elements<Paragraph>()
            .Select(p => ParagraphText(p).Trim())
            .Where(t => t.Length > 0));

    // Yalnızca yazı düğümleri (w:t) okunur. InnerText, hücreye eklenmiş kaşe/imza resminin
    // konum sayılarını da (wp:posOffset) metne katar: "Kemal Yetkili -149860-74930".
    private static string ParagraphText(Paragraph paragraph) =>
        string.Concat(paragraph.Descendants<Text>().Select(t => t.Text));
}
