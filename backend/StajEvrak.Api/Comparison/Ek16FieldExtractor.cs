using StajEvrak.Api.Parsing;

namespace StajEvrak.Api.Comparison;

// Ek-16'da bilgiler dört sütunlu tablolardadır (etiket | değer | etiket | değer);
// her değer solundaki en yakın etikete aittir. "Telefon No" gibi etiketler hem staj yeri hem
// işveren bölümünde olduğu için her bölüm kendi etiketleriyle ayrı okunur:
// ÖĞRENCİNİN → STAJ YAPILAN YERİN → İŞVEREN VEYA YETKİLİNİN → ÖĞRENCİNİN ONAYI
public class Ek16FieldExtractor
{
    // Bu kadar yakın X değerleri aynı sütun sayılır.
    private const double ColumnTolerance = 4;

    // Değer, etiketinden en fazla bu kadar yukarıda olabilir (aynı satırdaki küçük kaymalar).
    private const double RowTolerance = 3;

    // Hiç üst etiketi olmayan değer, sol sütundaki etiketten en fazla bu kadar yukarıda olabilir.
    private const double ValueAboveLabel = 20;

    // Fields boşsa etiketin değeri alınmaz (ör. "İmza / Kaşe": kaşenin içindeki yazı bir alana karışmasın).
    private sealed record Label(string Variant, Ek16Field[] Fields);

    private static readonly List<Label> StudentLabels = BuildLabels(Ek16Fields.All, Ek16Fields.Combined);
    private static readonly List<Label> WorkplaceLabels = BuildLabels(Ek16Fields.Workplace, []);
    private static readonly List<Label> EmployerLabels = BuildLabels(Ek16Fields.Employer, [], "imza kaşe", "imza");

    // Uzun yazılış önce denenir; böylece "t.c. kimlik no / uyruğu", "t.c. kimlik no" sanılmaz.
    private static List<Label> BuildLabels(IReadOnlyList<Ek16Field> fields,
        IReadOnlyList<(string Label, Ek16Field[] Fields)> combined, params string[] ignored) =>
        fields.SelectMany(f => f.LabelVariants.Select(v => new Label(v, new[] { f })))
            .Concat(combined.Select(c => new Label(Ek16Field.Simplify(c.Label), c.Fields)))
            .Concat(ignored.Select(v => new Label(Ek16Field.Simplify(v), [])))
            .OrderByDescending(l => l.Variant.Length)
            .ToList();

    public Dictionary<string, string> Extract(ParsedDocument parsed)
    {
        var found = new Dictionary<string, string>();
        if (!parsed.IsReadable)
            return found;

        var cells = parsed.Cells;
        var student = HeadingY(cells, double.MinValue, t => t == "ogrencinin") ?? double.MinValue;
        var workplace = HeadingY(cells, student, t => t.StartsWith("staj yapilan yerin"));
        var employer = HeadingY(cells, workplace ?? student, t => t.StartsWith("isveren veya yetkilinin"));
        var approval = HeadingY(cells, employer ?? workplace ?? student, t => t.StartsWith("ogrencinin onayi"));

        ExtractSection(Between(cells, student, workplace ?? employer ?? approval), StudentLabels, found);
        if (workplace is not null)
            ExtractSection(Between(cells, workplace.Value, employer ?? approval), WorkplaceLabels, found);
        if (employer is not null)
            ExtractSection(Between(cells, employer.Value, approval), EmployerLabels, found);

        return found;
    }

    // Bölüm başlığının Y değeri; "after"dan sonraki ilk eşleşme.
    private static double? HeadingY(IReadOnlyList<TextCell> cells, double after, Func<string, bool> matches) =>
        cells.Where(c => c.Y > after && matches(Ek16Field.Simplify(c.Text)))
            .Select(c => (double?)c.Y)
            .DefaultIfEmpty(null)
            .Min();

    // Başlık satırının kendisi bölüme dahil değildir (başlık bir değer sanılmasın).
    private static List<TextCell> Between(IReadOnlyList<TextCell> cells, double start, double? end) =>
        cells.Where(c => c.Y > start && c.Y < (end ?? double.MaxValue))
            .OrderBy(c => c.Y).ThenBy(c => c.X).ToList();

    private static void ExtractSection(List<TextCell> section, List<Label> labelSet, Dictionary<string, string> found)
    {
        var labels = new List<(TextCell Cell, Label Label, int End)>();
        var values = new List<TextCell>();
        var labelParts = new HashSet<TextCell>();

        foreach (var cell in section)
        {
            if (labelParts.Contains(cell))
                continue;

            var match = MatchWrappedLabel(cell, section, labelParts, labelSet) ?? MatchLabelAt(cell.Text, labelSet);
            if (match is null)
                values.Add(cell);
            else
                labels.Add((cell, match.Value.Label, match.Value.End));
        }

        var assigned = labels.ToDictionary(l => l.Cell, _ => new List<TextCell>());
        foreach (var value in values)
        {
            // Etiket sütunundaki metinler (ör. sağlık seçeneklerinin açıklamaları) değer değildir.
            if (labels.Any(l => Math.Abs(l.Cell.X - value.X) <= ColumnTolerance))
                continue;

            var owner = OwnerOf(value, labels.Select(l => l.Cell).ToList());
            if (owner is not null)
                assigned[owner].Add(value);
        }

        foreach (var (cell, label, end) in labels)
        {
            var cellsOfLabel = assigned[cell];
            var raw = cellsOfLabel.Count > 0
                ? string.Join(" ", cellsOfLabel.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => c.Text))
                : Rest(cell.Text, end);

            if (label.Fields.Length == 0)
                continue;

            if (label.Fields.Length == 1)
            {
                Add(found, label.Fields[0], raw);
                continue;
            }

            // Birleşik alan: "10000000146 / T.C." → kimlik no ve uyruk
            var parts = raw.Split('/', 2);
            if (parts.Length == 1 && cellsOfLabel.Count >= 2)
                parts = SplitWithoutSlash(cellsOfLabel, label.Fields[1].Key == Ek16Keys.Telefon) ?? parts;
            for (var i = 0; i < label.Fields.Length && i < parts.Length; i++)
                Add(found, label.Fields[i], parts[i]);
        }
    }

    // El yazısı fotoğrafta "/" okunmayabilir; değerler alt alta ya da yan yana ayrı hücrelerdeyse
    // ilk hücre birinci alana, kalanı ikinci alana yazılır: "ali@kocaeli.edu.tr" + "+90 555 111 22 33".
    // Telefon için kalan kısımda en az 7 rakam aranır; yoksa (ör. e-posta iki parçaya bölünmüş) bölünmez.
    // Kimlik no / uyruk için ilk kısım kimlik numarasına benzemeli (en az 9 rakam); yoksa başka
    // satırın yazısı karışmış olabilir ve uyruk sanılmasın diye bölünmez.
    private static string[]? SplitWithoutSlash(List<TextCell> cells, bool secondIsPhone)
    {
        var ordered = cells.OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
        for (var k = 1; k < ordered.Count; k++)
        {
            var first = string.Join(" ", ordered.Take(k).Select(c => c.Text));
            var second = string.Join(" ", ordered.Skip(k).Select(c => c.Text));
            var fits = secondIsPhone ? second.Count(char.IsDigit) >= 7 : first.Count(char.IsDigit) >= 9;
            if (fits)
                return [first, second];
        }
        return null;
    }

    // Dar sütunda alt satırlara bölünmüş etiketi birleştirir ("SAĞLIK YARDIM" / "STATÜSÜ (*)").
    private static (Label Label, int End)? MatchWrappedLabel(TextCell first, List<TextCell> cells,
        HashSet<TextCell> labelParts, List<Label> labelSet)
    {
        const double maxLineGap = 14;
        var single = MatchLabelAt(first.Text, labelSet);
        var singleLength = single?.Label.Variant.Length ?? 0;

        var text = first.Text;
        var parts = new List<TextCell>();
        var lastY = first.Y;
        (Label Label, int End)? best = null;
        var bestParts = 0;

        for (var k = 0; k < 2; k++)
        {
            var next = cells.FirstOrDefault(c => !labelParts.Contains(c) && !parts.Contains(c)
                && Math.Abs(c.X - first.X) <= ColumnTolerance && c.Y > lastY && c.Y - lastY <= maxLineGap);
            if (next is null)
                break;

            parts.Add(next);
            lastY = next.Y;
            text += " " + next.Text;

            var match = MatchLabelAt(text, labelSet);
            if (match is not null && match.Value.Label.Variant.Length > singleLength
                && Ek16Field.Simplify(Rest(text, match.Value.End)).Length == 0)
            {
                best = (match.Value.Label, first.Text.Length); // etiketin tamamı; hücrede değer kalmaz
                bestParts = parts.Count;
            }
        }

        if (best is null)
            return null;

        foreach (var part in parts.Take(bestParts))
            labelParts.Add(part);
        return best;
    }

    // Değerin solundaki en yakın etiket sütunu; o sütunda değerin hizasındaki veya üstündeki son etiket.
    private static TextCell? OwnerOf(TextCell value, List<TextCell> labels)
    {
        var left = labels
            .Where(l => l.X < value.X - ColumnTolerance && l.Y <= value.Y + RowTolerance)
            .ToList();
        if (left.Count > 0)
        {
            var columnX = left.Max(l => l.X);
            return left
                .Where(l => Math.Abs(l.X - columnX) <= ColumnTolerance)
                .OrderByDescending(l => l.Y)
                .First();
        }

        // Word'den alınan PDF'te etiket hücrede dikey ortalanır, değer hücrenin üstüne yaslanır:
        // bölümün ilk satırındaki değer etiketinden biraz yukarıda kalır. En yakın sol etiketi al.
        return labels
            .Where(l => l.X < value.X - ColumnTolerance && l.Y - value.Y <= ValueAboveLabel)
            .OrderByDescending(l => l.X)
            .ThenBy(l => l.Y)
            .FirstOrDefault();
    }

    private static void Add(Dictionary<string, string> found, Ek16Field field, string raw)
    {
        var value = field.Clean(raw);
        if (value.Length > 0 && !found.ContainsKey(field.Key))
            found[field.Key] = value;
    }

    private static (Label Label, int End)? MatchLabelAt(string text, List<Label> labelSet)
    {
        foreach (var label in labelSet)
        {
            var end = PrefixEnd(text, label.Variant);
            if (end >= 0)
                return (label, end);
        }
        return null;
    }

    private static int PrefixEnd(string text, string variant)
    {
        for (var i = 1; i <= text.Length; i++)
        {
            var simplified = Ek16Field.Simplify(text[..i]);
            if (simplified.Length > variant.Length)
                return -1;
            if (simplified == variant && (i == text.Length || !char.IsLetterOrDigit(text[i])))
                return i;
        }
        return -1;
    }

    private static string Rest(string text, int end) => text[end..].TrimStart(' ', '\t', ':', '-', '–', '(', '*', ')');
}
