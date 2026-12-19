using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// FOREIGN_ID_FORMAT: yabancı uyruklu öğrencide 11 hane ve numara 99 ile başlamalı.
public class ForeignIdFormatRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var id = context.Value(Ek16Keys.TcNo);
        if (id is null || FieldParsers.IsTurkishCitizen(context.Value(Ek16Keys.Uyruk)) != false)
            yield break;

        if (id.Length != 11 || !FieldParsers.IsAllDigits(id) || !id.StartsWith("99"))
            yield return Error("FOREIGN_ID_FORMAT", IssueGroup.Kimlik, Ek16Keys.TcNo,
                "Yabancı uyruklu öğrencinin kimlik numarası 11 haneli olmalı ve 99 ile başlamalı.");
    }
}