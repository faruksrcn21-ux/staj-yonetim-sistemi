using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Validation.Rules;

// ONAY_EMPTY: öğrenci onay ve staj danışmanı onay kısımları boş olmalı (doküman 6.4).
// Bu bilgi OCR (fotoğraf/taranmış belge) ve Word okuyucusundan gelir; metinli PDF ve .doc'ta SignatureNoticeRule tek uyarı verir.
public class ApprovalEmptyRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Sections =
    {
        (OcrResult.OgrenciOnay, "Öğrenci onay"),
        (OcrResult.DanismanOnay, "Staj danışmanı onay"),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        if (context.Ocr is null) yield break;

        foreach (var (key, label) in Sections)
        {
            var section = context.Ocr.Section(key);

            if (section is null || section.Empty is null)
            {
                yield return Warning("ONAY_EMPTY", IssueGroup.ImzaOnay, key,
                    $"{label} kısmı OCR ile kontrol edilemedi; admin kontrol etmeli.");
                continue;
            }

            if (section.Empty == false)
                yield return Error("ONAY_EMPTY", IssueGroup.ImzaOnay, key,
                    $"{label} kısmı boş olmalı; öğrenci ve danışman onayı belge teslim edildikten sonra doldurulur.");
        }
    }
}