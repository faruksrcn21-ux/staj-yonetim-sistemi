using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.Validation.Rules;

// REQUIRED_EMPTY: belgede boş kalan her zorunlu alan için ayrı sorun (doküman 4.5).
// Faks, web ve mühendis bölümü zorunlu değildir. Belgeden hiç alan okunamadıysa çalışmaz.
// İşveren alanlarını EmployerFieldsRule bildirir; aynı eksiği iki kez göstermemek için burada yok.
public class RequiredEmptyRule : ValidationRuleBase
{
    private static readonly (string Key, string Label)[] Required =
    {
        (Ek16Keys.AdSoyad, "Ad soyad"),
        (Ek16Keys.TcNo, "TC kimlik no"),
        (Ek16Keys.Uyruk, "Uyruk"),
        (Ek16Keys.OgrenciNo, "Öğrenci no"),
        (Ek16Keys.DogumTarihi, "Doğum tarihi"),
        (Ek16Keys.Adres, "İkametgâh adresi"),
        (Ek16Keys.Bolum, "Bölüm"),
        (Ek16Keys.TeslimYili, "Öğretim yılı"),
        (Ek16Keys.EskiStajGun, "Daha önce yaptığı staj gün sayısı"),
        (Ek16Keys.Email, "E-posta"),
        (Ek16Keys.Telefon, "Telefon"),
        (Ek16Keys.SaglikYardimi, "Sağlık yardım statüsü"),
        (Ek16Keys.IsyeriAdi, "Staj yeri adı"),
        (Ek16Keys.HizmetAlani, "Hizmet alanı"),
        (Ek16Keys.IsyeriAdres, "Staj yeri adresi"),
        (Ek16Keys.IsyeriTelefon, "Staj yeri telefonu"),
        (Ek16Keys.IsyeriEmail, "Staj yeri e-postası"),
        (Ek16Keys.StajBaslangic, "Staj başlama tarihi"),
        (Ek16Keys.StajBitis, "Staj bitiş tarihi"),
        (Ek16Keys.StajGunSayisi, "Staj gün sayısı"),
        (Ek16Keys.CalisanSayisi, "Çalışan sayısı"),
        (Ek16Keys.MuhendisSayisi, "Mühendis sayısı"),
        (Ek16Keys.Yurtdisi, "Yurt dışı stajı"),
        (Ek16Keys.HaftaSonuCalisiliyor, "Hafta sonu çalışılıyor mu"),
        (Ek16Keys.UcretAliyor, "Ücret alıyor mu"),
    };

    public override IEnumerable<ValidationIssue> Validate(ValidationContext context)
    {
        // Belge okunamadıysa (ya da hiçbir alan tanınmadıysa) "boş alan" demek anlamsız.
        if (context.FromDocument.Count == 0) yield break;

        foreach (var (key, label) in Required)
        {
            if (!context.FromDocument.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                yield return Error("REQUIRED_EMPTY", IssueGroup.BosAlan, key,
                    $"{label} belgede boş bırakılmış.");
        }
    }
}