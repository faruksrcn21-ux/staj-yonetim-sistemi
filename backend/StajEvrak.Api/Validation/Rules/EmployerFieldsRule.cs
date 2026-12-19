using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// ISVEREN_FIELDS: işveren kısmı tamamen dolu olmalı (ad soyad, unvan, e-posta, telefon). Doküman 6.4.
public class EmployerFieldsRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Fields =
    {
        (Ek16Keys.IsverenAdSoyad, "adı soyadı"),
        (Ek16Keys.IsverenUnvan, "görevi/unvanı"),
        (Ek16Keys.IsverenEmail, "e-posta adresi"),
        (Ek16Keys.IsverenTelefon, "telefon numarası"),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        foreach (var (key, label) in Fields)
        {
            if (context.Value(key) is null)
                yield return Error("ISVEREN_FIELDS", IssueGroup.ImzaOnay, key,
                    $"İşveren {label} boş bırakılmış; işveren kısmı tamamen dolu olmalı.");
        }
    }
}