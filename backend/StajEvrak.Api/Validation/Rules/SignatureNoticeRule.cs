namespace StajEvrak.Api.Validation.Rules;

// İmza/kaşe bilgisi yoksa (metinli PDF, eski .doc) imza, kaşe ve onay kısımları otomatik kontrol edilemez.
// Üç ayrı kural yerine tek bir uyarı verilir ve kontrol admine bırakılır (sözleşme 6.3).
public class SignatureNoticeRule : ValidationRuleBase
{
    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        if (context.Ocr is not null) yield break;

        yield return Warning("SIGNATURE_MANUAL_CHECK", IssueGroup.ImzaOnay, "imzaOnay",
            "İmza, kaşe ve onay kısımları admin tarafından kontrol edilmeli.");
    }
}