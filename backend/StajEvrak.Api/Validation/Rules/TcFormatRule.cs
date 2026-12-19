using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// TC_FORMAT: uyruğu T.C. olanlar için 11 hane, sadece rakam, ilk hane 0 olamaz.
public class TcFormatRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var tc = context.Value(Ek16Keys.TcNo);
        if (tc is null || FieldParsers.IsTurkishCitizen(context.Value(Ek16Keys.Uyruk)) != true)
            yield break;

        if (tc.Length != 11 || !FieldParsers.IsAllDigits(tc) || tc[0] == '0')
            yield return Error("TC_FORMAT", IssueGroup.Kimlik, Ek16Keys.TcNo,
                "T.C. kimlik no 11 haneli olmalı, sadece rakam içermeli ve 0 ile başlamamalı.");
    }
}