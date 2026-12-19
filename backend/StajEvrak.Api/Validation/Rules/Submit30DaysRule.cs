using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// SUBMIT_30_DAYS: belge en geç staj başlangıcından 30 gün önce teslim edilmeli (Staj Yönergesi Md.19).
// Değilse öneri verir: tarih hâlâ gelecekteyse "en geç teslim tarihi", geçmişse "staj başlangıcı en erken ...".
public class Submit30DaysRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        if (!FieldParsers.TryParseDate(context.Value(Ek16Keys.StajBaslangic), out var start))
            yield break;

        var uploaded = DateOnly.FromDateTime(context.UploadedAt);
        var latestSubmit = start.AddDays(-30);
        if (uploaded <= latestSubmit) yield break;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var suggestion = latestSubmit >= today
            ? $"En geç teslim tarihi: {FieldParsers.FormatDate(latestSubmit)}"
            : $"Staj başlangıcı en erken: {FieldParsers.FormatDate(uploaded.AddDays(30))}";

        yield return Error("SUBMIT_30_DAYS", IssueGroup.Tarih, Ek16Keys.StajBaslangic,
            "Belge staj başlangıcından en az 30 gün önce teslim edilmeli.", suggestion);
    }
}