using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// TC_CHECKSUM (isteğe bağlı, uyarı): T.C. kimlik algoritması (10. ve 11. hane).
public class TcChecksumRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var tc = context.Value(Ek16Keys.TcNo);
        if (tc is null || FieldParsers.IsTurkishCitizen(context.Value(Ek16Keys.Uyruk)) != true)
            yield break;
        if (tc.Length != 11 || !FieldParsers.IsAllDigits(tc) || tc[0] == '0')
            yield break; // biçim hatasını TcFormatRule bildirir

        if (!IsValid(tc))
            yield return Warning("TC_CHECKSUM", IssueGroup.Kimlik, Ek16Keys.TcNo,
                "T.C. kimlik no algoritma kontrolünden geçmedi (son iki hane tutarsız).");
    }

    private static bool IsValid(string tc)
    {
        var d = tc.Select(c => c - '0').ToArray();
        var odd = d[0] + d[2] + d[4] + d[6] + d[8];
        var even = d[1] + d[3] + d[5] + d[7];

        var tenth = ((odd * 7) - even) % 10;
        if (tenth < 0) tenth += 10;
        var eleventh = d.Take(10).Sum() % 10;

        return d[9] == tenth && d[10] == eleventh;
    }
}