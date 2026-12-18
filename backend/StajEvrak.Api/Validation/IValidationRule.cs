namespace StajEvrak.Api.Validation;

// Soyutlama: her doğrulama kuralı (Bölüm 6) bu arayüzü uygular.
// Çok biçimlilik: ValidationEngine hangi kural olduğunu bilmeden Validate() çağırır.
// Bu arayüzü uygulayan her sınıf otomatik bulunur; DI kaydı gerekmez.
public interface IValidationRule
{
    IEnumerable<ValidationIssue> Validate(ValidationContext context);
}
