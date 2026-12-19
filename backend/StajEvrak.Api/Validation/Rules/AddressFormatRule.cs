using System.Text.RegularExpressions;
using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// ADDRESS_FORMAT: Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl; bu sırayla ve eksiksiz.
// Öğrenci adresi hata, işyeri adresi uyarı olarak raporlanır. Adres boşsa REQUIRED_EMPTY bildirir.
public class AddressFormatRule : ValidationRuleBase
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string ExpectedOrder = "Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl";

    private static readonly (string Name, Regex Pattern)[] Parts =
    {
        ("Mahalle", new Regex(@"\bmah(alle(si)?)?\b\.?", Options)),
        ("Cadde/Sokak", new Regex(@"\b(cad(de(si)?)?|sok(ak|ağı)?|sk|bulvar[ıi]?|blv|bulv)\b\.?", Options)),
        ("Bina No", new Regex(@"\bno\s*[:.]?\s*\d+", Options)),
        ("Daire No", new Regex(@"\b(daire|d)\s*[:.]?\s*\d+", Options)),
        ("İlçe/İl", new Regex(@"\p{L}+\s*/\s*\p{L}+\s*$", Options)),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        var student = Check(context.Value(Ek16Keys.Adres));
        if (student is not null)
            yield return Error("ADDRESS_FORMAT", IssueGroup.Iletisim, Ek16Keys.Adres, student);

        var workplace = Check(context.Value(Ek16Keys.IsyeriAdres));
        if (workplace is not null)
            yield return Warning("ADDRESS_FORMAT", IssueGroup.Iletisim, Ek16Keys.IsyeriAdres, workplace);
    }

    // Sorun yoksa null, varsa kullanıcıya gösterilecek mesajı döner.
    private static string? Check(string? address)
    {
        if (address is null) return null;

        var missing = new List<string>();
        var lastIndex = -1;
        var outOfOrder = false;

        foreach (var (name, pattern) in Parts)
        {
            var match = pattern.Match(address);
            if (!match.Success) { missing.Add(name); continue; }

            if (match.Index < lastIndex) outOfOrder = true;
            lastIndex = match.Index;
        }

        if (missing.Count > 0)
            return $"Adres eksik: {string.Join(", ", missing)}. Beklenen sıra: {ExpectedOrder}.";
        if (outOfOrder)
            return $"Adres bölümleri şu sırayla yazılmalı: {ExpectedOrder}.";
        return null;
    }
}