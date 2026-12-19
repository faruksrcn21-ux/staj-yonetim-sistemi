using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// ENGINEER_MIN: mühendis sayısı en az 1 olmalı (doküman 6.5). Alan boşsa REQUIRED_EMPTY bildirir.
public class EngineerMinRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var raw = context.Value(Ek16Keys.MuhendisSayisi);
        if (raw is null) yield break;

        if (!FieldParsers.TryParseCount(raw, out var count) || count < 1)
            yield return Error("ENGINEER_MIN", IssueGroup.Muhendis, Ek16Keys.MuhendisSayisi,
                "Staj yerinde en az 1 mühendis bulunmalı (mühendis sayısı en az 1 olmalı).");
    }
}