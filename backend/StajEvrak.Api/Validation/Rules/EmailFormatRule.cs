using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// EMAIL_FORMAT: öğrenci, işyeri ve işveren e-postası geçerli biçimde olmalı (ad@alanadi.uzanti).
public class EmailFormatRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Fields =
    {
        (Ek16Keys.Email, "E-posta"),
        (Ek16Keys.IsyeriEmail, "İşyeri e-postası"),
        (Ek16Keys.IsverenEmail, "İşveren e-postası"),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        foreach (var (key, label) in Fields)
        {
            var value = context.Value(key);
            if (value is null || FieldParsers.IsValidEmail(value)) continue;

            yield return Error("EMAIL_FORMAT", IssueGroup.Iletisim, key,
                $"{label} geçerli bir e-posta adresi olmalı (örn. ad@alanadi.uzanti).");
        }
    }
}