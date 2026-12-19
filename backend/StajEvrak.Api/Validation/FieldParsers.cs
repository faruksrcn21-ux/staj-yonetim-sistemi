using System.Globalization;
using System.Text.RegularExpressions;

namespace StajEvrak.Api.Validation;

// Kuralların ortak kullandığı küçük yardımcılar: tarih, uyruk, telefon, e-posta.
public static class FieldParsers
{
    private static readonly string[] DateFormats =
        { "yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy" };

    private static readonly CultureInfo Turkish = new("tr-TR");
    private static readonly Regex PhoneRegex = new(@"^\+90 \d{3} \d{3} \d{2} \d{2}$", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    // Elle girilen tarih yyyy-MM-dd, belgeden okunan dd.MM.yyyy gelebilir; ikisini de dener.
    public static bool TryParseDate(string? value, out DateOnly date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(value) &&
               DateOnly.TryParseExact(value.Trim(), DateFormats, CultureInfo.InvariantCulture,
                                      DateTimeStyles.None, out date);
    }
        // "3" gibi sadece rakamdan oluşan sayıları okur; işaret, boşluk ve harf kabul edilmez.
        public static bool TryParseCount(string? value, out int count)
        {
            count = 0;
            return !string.IsNullOrWhiteSpace(value) &&
                   int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count);
        }

    public static string FormatDate(DateOnly date) =>
        date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    // true: T.C. vatandaşı, false: yabancı uyruklu, null: uyruk bilinmiyor.
    public static bool? IsTurkishCitizen(string? nationality)
    {
        if (string.IsNullOrWhiteSpace(nationality)) return null;
        var n = nationality.Trim().ToUpper(Turkish).Replace(".", "").Replace(" ", "");
        return n == "TC" || n.StartsWith("TÜRK") || n.StartsWith("TURK");
    }

    public static bool IsAllDigits(string value) => value.All(c => c is >= '0' and <= '9');

    public static bool IsValidPhone(string? value) => value is not null && PhoneRegex.IsMatch(value.Trim());

    public static bool IsValidEmail(string? value) => value is not null && EmailRegex.IsMatch(value.Trim());

    // "+905342345423", "0534 234 54 23" gibi yazımları +90 xxx xxx xx xx biçimine çevirir; olmazsa null.
    public static string? SuggestPhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var digits = new string(value.Where(c => c is >= '0' and <= '9').ToArray());

        // "+90 262 000 33" eksik numaradır: baştaki 90 ülke kodudur, alan koduna katılmaz.
        if (value.TrimStart().StartsWith('+'))
            return digits.Length == 12 && digits.StartsWith("90") ? Format(digits[2..]) : null;

        if (digits.Length == 12 && digits.StartsWith("90")) digits = digits[2..];
        else if (digits.Length == 11 && digits.StartsWith("0")) digits = digits[1..];

        return digits.Length == 10 ? Format(digits) : null;
    }

    private static string Format(string tenDigits) =>
        $"+90 {tenDigits[..3]} {tenDigits[3..6]} {tenDigits[6..8]} {tenDigits[8..]}";
}