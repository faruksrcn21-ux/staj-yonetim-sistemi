using StajEvrak.Api.Comparison;
using StajEvrak.Api.StajGunleri;

namespace StajEvrak.Api.Validation.Rules;

// Doküman 6.3 staj gün sayısı kontrolü:
//  1. Öğrenci haftalık staj günlerini ve tarih aralığını seçer (elle giriş).
//  2. Sistem aralıktaki staj günlerini hesaplar, resmi tatilleri çıkarır.
//  3. Hesaplanan gün ve seçilen tarihler belgedekiyle karşılaştırılır; uyuşmazlık raporda gösterilir.
public class WorkdayMismatchRule : IValidationRule
{
    public IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        // Elle giriş yoksa öğrenci henüz gün seçmedi; rapor notu zaten "bekleniyor" der.
        if (context.Entered.Count == 0)
            yield break;

        // Tarih aralığı: öğrencinin seçtiği, yoksa belgedeki. Eksik/ters tarihi başka kurallar bildirir.
        if (!DateField.TryParse(context.Value(Ek16Keys.StajBaslangic), out var start)
            || !DateField.TryParse(context.Value(Ek16Keys.StajBitis), out var end)
            || end < start || end.DayNumber - start.DayNumber > StajGunuHesaplayici.MaxRangeDays)
            yield break;

        context.Entered.TryGetValue(Ek16Keys.StajGunleri, out var selectedDays);
        if (!StajGunuHesaplayici.TryParseDays(selectedDays, out var days, out var error))
        {
            yield return Error(Ek16Keys.StajGunleri, error + " Staj günü hesaplanamadı.",
                "Bilgilerimi gir ekranından staj yapacağınız günleri seçin.");
            yield break;
        }

        foreach (var issue in DateIssues(context))
            yield return issue;

        var result = StajGunuHesaplayici.Hesapla(start, end, days);
        if (result.BilinmeyenYillar.Count > 0)
            yield return new ValidationIssue("WORKDAY_UNKNOWN_HOLIDAYS", IssueGroup.StajGunu, Ek16Keys.StajGunSayisi,
                IssueSeverity.Warning,
                $"{string.Join(", ", result.BilinmeyenYillar)} yılının dini bayram tarihleri sistemde yok; staj günü hesabı eksik olabilir.");

        if (DocumentDayCount(context) is not { } written || written == result.GunSayisi)
            yield break;

        var holidays = result.Tatiller.Count == 0 ? null
            : "Çıkarılan resmi tatiller: " + string.Join(", ", result.Tatiller.Select(t => $"{t.Tarih:dd.MM.yyyy} {t.Ad}"));
        yield return Error(Ek16Keys.StajGunSayisi,
            $"Seçilen günlere göre staj {result.GunSayisi} gün (resmi tatiller çıkarıldı), belgede {written} gün yazıyor.",
            holidays);
    }

    // Öğrencinin seçtiği tarihler, belgede yazan staj tarihleriyle aynı olmalı.
    private static IEnumerable<ValidationIssue> DateIssues(ValidationContext context)
    {
        foreach (var (key, label) in new[] { (Ek16Keys.StajBaslangic, "başlama"), (Ek16Keys.StajBitis, "bitiş") })
        {
            context.Entered.TryGetValue(key, out var entered);
            context.FromDocument.TryGetValue(key, out var found);
            if (DateField.TryParse(entered, out var selected) && DateField.TryParse(found, out var written) && selected != written)
                yield return new ValidationIssue("WORKDAY_DATES", IssueGroup.StajGunu, key, IssueSeverity.Error,
                    $"Seçilen staj {label} tarihi ({selected:dd.MM.yyyy}) belgedeki tarihle ({written:dd.MM.yyyy}) aynı değil.");
        }
    }

    // Belgede yazan staj gün sayısı; belge okunamadıysa elle girilen.
    private static int? DocumentDayCount(ValidationContext context)
    {
        foreach (var source in new[] { context.FromDocument, context.Entered })
            if (source.TryGetValue(Ek16Keys.StajGunSayisi, out var text)
                && int.TryParse(new string(text.Where(char.IsDigit).ToArray()), out var days))
                return days;
        return null;
    }

    private static ValidationIssue Error(string field, string message, string? suggestion = null) =>
        new("WORKDAY_MISMATCH", IssueGroup.StajGunu, field, IssueSeverity.Error, message, suggestion);
}
