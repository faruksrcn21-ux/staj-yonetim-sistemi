using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// ENGINEER_DEPT (uyarı): mühendis sayısı 5'ten azsa mühendisin mezun olduğu bölüm sorulur (doküman 6.5).
// 0 veya geçersiz sayıyı ENGINEER_MIN bildirir, burada tekrarlanmaz.
public class EngineerDeptRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        if (!FieldParsers.TryParseCount(context.Value(Ek16Keys.MuhendisSayisi), out var count)
            || count < 1 || count >= 5)
            yield break;

        if (context.Value(Ek16Keys.MuhendisBolumu) is null)
            yield return Warning("ENGINEER_DEPT", IssueGroup.Muhendis, Ek16Keys.MuhendisBolumu,
                $"Mühendis sayısı {count} (5'ten az): mühendisin mezun olduğu bölümü belirtin.");
    }
}