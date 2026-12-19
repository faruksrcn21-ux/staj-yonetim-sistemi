using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// PHONE_FORMAT: telefon, işyeri telefonu, işveren telefonu ve (doluysa) faks +90 xxx xxx xx xx olmalı.
public class PhoneFormatRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Fields =
    {
        (Ek16Keys.Telefon, "Telefon"),
        (Ek16Keys.IsyeriTelefon, "İşyeri telefonu"),
        (Ek16Keys.IsverenTelefon, "İşveren telefonu"),
        (Ek16Keys.IsyeriFaks, "İşyeri faksı"),   // faks boş bırakılabilir: boşsa atlanır
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        foreach (var (key, label) in Fields)
        {
            var value = context.Value(key);
            if (value is null || FieldParsers.IsValidPhone(value)) continue;

            var suggested = FieldParsers.SuggestPhone(value);
            yield return Error("PHONE_FORMAT", IssueGroup.Iletisim, key,
                $"{label} +90 xxx xxx xx xx biçiminde olmalı.",
                suggested is null ? null : $"Önerilen yazım: {suggested}");
        }
    }
}