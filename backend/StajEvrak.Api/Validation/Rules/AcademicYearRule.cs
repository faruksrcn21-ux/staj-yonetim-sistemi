using System.Text.RegularExpressions;
using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// ACADEMIC_YEAR: öğretim yılı ardışık iki yıl (2025-2026), yarıyıl dolu (Güz/Bahar/Yaz),
// staj tarihleri o öğretim yılının içinde (1 Eylül - 30 Eylül) ve bitiş başlangıçtan önce değil.
// Ek-16'da yıl ve yarıyıl tek alanda yazılır ("2025-2026 Bahar"); elle girilmemişse yarıyıl oradan alınır.
public class AcademicYearRule : ValidationRuleBase
{
    private static readonly Regex YearRegex = new(
        @"^(\d{4})\s*-\s*(\d{4})(?:\s+(Güz|Bahar|Yaz))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] Semesters = { "Güz", "Bahar", "Yaz" };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var raw = context.Value(Ek16Keys.TeslimYili);
        if (raw is null) yield break; // boşsa REQUIRED_EMPTY bildirir

        var match = YearRegex.Match(raw);
        if (!match.Success)
        {
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.TeslimYili,
                "Öğretim yılı ardışık iki yıl olarak yazılmalı (örn. 2025-2026).");
            yield break;
        }

        var startYear = int.Parse(match.Groups[1].Value);
        var endYear = int.Parse(match.Groups[2].Value);
        if (endYear != startYear + 1)
        {
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.TeslimYili,
                "Öğretim yılı ardışık iki yıl olmalı (örn. 2025-2026).");
            yield break;
        }

        var semester = context.Value(Ek16Keys.Yariyil) ?? (match.Groups[3].Success ? match.Groups[3].Value : null);
        if (semester is null)
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.Yariyil,
                "Yarıyıl (Güz, Bahar veya Yaz) belirtilmeli.");
        else if (!Semesters.Contains(semester, StringComparer.OrdinalIgnoreCase))
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.Yariyil,
                "Yarıyıl Güz, Bahar veya Yaz olmalı.");

        var yearStart = new DateOnly(startYear, 9, 1);
        var yearEnd = new DateOnly(endYear, 9, 30);
        var range = $"{FieldParsers.FormatDate(yearStart)} - {FieldParsers.FormatDate(yearEnd)}";

        DateOnly? begin = null, end = null;
        if (FieldParsers.TryParseDate(context.Value(Ek16Keys.StajBaslangic), out var b)) begin = b;
        if (FieldParsers.TryParseDate(context.Value(Ek16Keys.StajBitis), out var e)) end = e;

        if (begin is { } bd && (bd < yearStart || bd > yearEnd))
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.StajBaslangic,
                $"Staj başlangıcı {startYear}-{endYear} öğretim yılı içinde olmalı ({range}).");

        if (end is { } ed && (ed < yearStart || ed > yearEnd))
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.StajBitis,
                $"Staj bitişi {startYear}-{endYear} öğretim yılı içinde olmalı ({range}).");

        if (begin is { } b2 && end is { } e2 && e2 < b2)
            yield return Error("ACADEMIC_YEAR", IssueGroup.Tarih, Ek16Keys.StajBitis,
                "Staj bitiş tarihi başlangıç tarihinden önce olamaz.");
    }
}