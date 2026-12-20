using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using StajEvrak.Api.Comparison;
using StajEvrak.Api.Models;
using StajEvrak.Api.Validation;

namespace StajEvrak.Api.Ek17;

// Document nesnesindeki ManualFormData ve ParsedData JSON alanlarını okuyup Ek17Row'a dönüştürür.
// Değer önceliği ValidationContext.Value() ile aynıdır: önce elle girilen, yoksa belgeden okunan.
public class Ek17RowMapper
{
    private static readonly HealthStatusField HealthStatusField =
        Ek16Fields.All.OfType<HealthStatusField>().First();

    private static readonly YesNoField AbroadField =
        Ek16Fields.Workplace.OfType<YesNoField>().First(f => f.Key == Ek16Keys.Yurtdisi);

    private static readonly Regex AcademicYearRegex = new(@"(\d{4})\s*[-–/]\s*(\d{4})", RegexOptions.Compiled);
    private static readonly Regex TrailingSemesterRegex = new(@"\s+(Güz|Bahar|Yaz)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Ek17Row Map(Document document)
    {
        var entered = ReadJsonFields(document.ManualFormData);
        var fromDocument = ReadJsonFields(document.ParsedData);

        // Mevcut ValidationContext.Value() öncelik kuralı yeniden kullanılır.
        var context = new ValidationContext(entered, fromDocument, null, null, document.UploadedAt);

        var (firstName, lastName) = SplitFullName(context.Value(Ek16Keys.AdSoyad));
        var tcNo = context.Value(Ek16Keys.TcNo) ?? string.Empty;
        var nationality = context.Value(Ek16Keys.Uyruk) ?? string.Empty;
        var birthDate = FormatDate(context.Value(Ek16Keys.DogumTarihi));
        var healthStatusCode = MapHealthStatusCode(context.Value(Ek16Keys.SaglikYardimi));
        var startDate = FormatDate(context.Value(Ek16Keys.StajBaslangic));
        var endDate = FormatDate(context.Value(Ek16Keys.StajBitis));
        var internshipDays = context.Value(Ek16Keys.StajGunSayisi) ?? string.Empty;
        var isAbroad = MapYesNo(context.Value(Ek16Keys.Yurtdisi));
        var workplace = FormatWorkplace(
            context.Value(Ek16Keys.IsyeriAdi),
            context.Value(Ek16Keys.IsyeriAdres));
        var department = context.Value(Ek16Keys.Bolum) ?? string.Empty;
        var academicYear = ExtractAcademicYear(context.Value(Ek16Keys.TeslimYili));

        return new Ek17Row(
            FirstName: firstName,
            LastName: lastName,
            TcNo: tcNo,
            Nationality: nationality,
            BirthDate: birthDate,
            HealthStatusCode: healthStatusCode,
            InternshipStartDate: startDate,
            InternshipEndDate: endDate,
            InternshipDays: internshipDays,
            IsAbroad: isAbroad,
            WorkplaceNameAndAddress: workplace,
            Department: department,
            AcademicYear: academicYear);
    }

    // DocumentComparisonService ile aynı JSON sözlük okuma mantığı.
    private static Dictionary<string, string> ReadJsonFields(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            if (raw is null)
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in raw)
            {
                result[key] = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString() ?? string.Empty,
                    JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                    _ => value.ToString(),
                };
            }

            return result;
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    // Son kelime soyadı, önceki kelimeler adı oluşturur. Tek kelime varsa sadece ad olarak alınır.
    private static (string FirstName, string LastName) SplitFullName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return (string.Empty, string.Empty);

        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => (string.Empty, string.Empty),
            1 => (parts[0], string.Empty),
            _ => (string.Join(" ", parts[..^1]), parts[^1]),
        };
    }

    // yyyy-MM-dd, dd.MM.yyyy vb. tüm desteklenen biçimleri dd.MM.yyyy metnine çevirir.
    private static string FormatDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        return DateField.TryParse(raw, out var date)
            ? FieldParsers.FormatDate(date)
            : raw.Trim();
    }

    // Ek-16'daki tam metni (veya numarayı) HealthStatusField seçenek listesindeki 1-6 sırasına çevirir.
    private static string MapHealthStatusCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        for (var i = 0; i < HealthStatusField.Options.Count; i++)
        {
            if (HealthStatusField.Matches(raw, HealthStatusField.Options[i]))
                return (i + 1).ToString(CultureInfo.InvariantCulture);
        }

        return string.Empty;
    }

    private static string MapYesNo(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        return AbroadField.Clean(raw);
    }

    private static string FormatWorkplace(string? name, string? address)
    {
        var cleanName = name?.Trim() ?? string.Empty;
        var cleanAddress = address?.Trim() ?? string.Empty;

        if (cleanName.Length > 0 && cleanAddress.Length > 0)
            return $"{cleanName} - {cleanAddress}";

        return cleanName.Length > 0 ? cleanName : cleanAddress;
    }

    // "2025-2026 Bahar" gibi değerden sadece "2025-2026" öğretim yılını çıkarır.
    internal static string ExtractAcademicYear(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var trimmed = raw.Trim();
        var match = AcademicYearRegex.Match(trimmed);
        if (match.Success)
            return $"{match.Groups[1].Value}-{match.Groups[2].Value}";

        return TrailingSemesterRegex.Replace(trimmed, string.Empty).Trim();
    }
}
