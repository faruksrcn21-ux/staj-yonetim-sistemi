using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Validation.Rules;

// ISVEREN_IMZA_KASE: işveren imzası ve kaşesi bulunmalı (doküman 6.4). OCR ya da Word okuyucusunun sonucuna
// bağlıdır (Word'de kaşe/imza işveren tablosuna eklenmiş resimdir).
public class EmployerSignatureStampRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Sections =
    {
        (OcrResult.IsverenImza, "İşveren imzası"),
        (OcrResult.IsverenKase, "İşveren kaşesi"),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        if (context.Ocr is null) yield break;

        foreach (var (key, label) in Sections)
        {
            var section = context.Ocr.Section(key);

            if (section is null || section.Present is null)
            {
                yield return Warning("ISVEREN_IMZA_KASE", IssueGroup.ImzaOnay, key,
                    $"{label} OCR ile kontrol edilemedi; admin kontrol etmeli.");
                continue;
            }

            if (section.Present == false)
                yield return Error("ISVEREN_IMZA_KASE", IssueGroup.ImzaOnay, key,
                    $"{label} bulunamadı; işveren kısmında imza ve kaşe bulunmalı.");
        }
    }
}