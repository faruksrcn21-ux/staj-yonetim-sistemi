using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// CONTACT_REQUIRED: e-posta ve telefon ikisi de dolu olmalı (öğrenci ve staj yeri için). Faks zorunlu değil.
public class ContactRequiredRule : ValidationRuleBase
{
    private static readonly (string Owner, string EmailKey, string PhoneKey)[] Pairs =
    {
        ("Öğrenci", Ek16Keys.Email, Ek16Keys.Telefon),
        ("Staj yeri", Ek16Keys.IsyeriEmail, Ek16Keys.IsyeriTelefon),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        foreach (var (owner, emailKey, phoneKey) in Pairs)
        {
            if (context.Value(emailKey) is null)
                yield return Error("CONTACT_REQUIRED", IssueGroup.Iletisim, emailKey,
                    $"{owner} e-posta adresi zorunludur (e-posta ve telefonun ikisi de bulunmalı).");

            if (context.Value(phoneKey) is null)
                yield return Error("CONTACT_REQUIRED", IssueGroup.Iletisim, phoneKey,
                    $"{owner} telefon numarası zorunludur (e-posta ve telefonun ikisi de bulunmalı).");
        }
    }
}