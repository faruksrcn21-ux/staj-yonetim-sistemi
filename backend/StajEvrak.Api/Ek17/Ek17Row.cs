namespace StajEvrak.Api.Ek17;

// Ek-17 tablosundaki tek bir öğrenci satırının değişmez (immutable) veri modeli.
// Kapsülleme: tüm alanlar oluşturulduktan sonra değiştirilemez.
public sealed record Ek17Row(
    string FirstName,
    string LastName,
    string TcNo,
    string Nationality,
    string BirthDate,
    string HealthStatusCode,
    string InternshipStartDate,
    string InternshipEndDate,
    string InternshipDays,
    string IsAbroad,
    string WorkplaceNameAndAddress,
    string Department,
    string AcademicYear)
{
    // Şablon dipnotu: 99 ile başlayan yabancı kimlik numaralarında alt satıra uyruk da yazılır.
    public string TcNoCellValue =>
        !string.IsNullOrEmpty(TcNo)
        && TcNo.StartsWith("99", StringComparison.Ordinal)
        && !string.IsNullOrEmpty(Nationality)
            ? $"{TcNo}\n{Nationality}"
            : TcNo;
}
