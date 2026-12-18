namespace StajEvrak.Api.Validation;

// Kuralın bulduğu tek sorun. Frontend bunu Group'a göre gruplayıp gösterir.
// Severity: Error belgeyi Hatalı/Eksik yapar, Warning sadece uyarıdır.
public sealed record ValidationIssue(
    string Code,
    string Group,
    string Field,
    string Severity,
    string Message,
    string? Suggestion = null)
{
    public bool IsError => Severity == IssueSeverity.Error;
}

public static class IssueSeverity
{
    public const string Error = "error";
    public const string Warning = "warning";
}

public static class IssueGroup
{
    public const string Kimlik = "Kimlik";
    public const string Iletisim = "İletişim";
    public const string Tarih = "Tarih";
    public const string StajGunu = "Staj Günü";
    public const string ImzaOnay = "İmza/Onay";
    public const string Muhendis = "Mühendis";
    public const string BosAlan = "Boş Alan";
    public const string Diger = "Diğer";
}
