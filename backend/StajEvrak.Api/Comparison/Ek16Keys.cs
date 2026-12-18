namespace StajEvrak.Api.Comparison;

// Elle girilen form (ManualFormData) ile belgeden okunan alanların ortak anahtarları.
// Frontend aynı anahtarları gönderir; kurallar bu sabitlerle okur, metin olarak yazılmaz.
public static class Ek16Keys
{
    // Öğrenci (test veri setindeki 12 sütun)
    public const string AdSoyad = "adSoyad";
    public const string TcNo = "tcNo";
    public const string Uyruk = "uyruk";
    public const string OgrenciNo = "ogrenciNo";
    public const string DogumTarihi = "dogumTarihi";        // yyyy-MM-dd
    public const string Adres = "adres";
    public const string Bolum = "bolum";
    public const string TeslimYili = "teslimYili";          // 2025-2026
    public const string EskiStajGun = "eskiStajGun";
    public const string Email = "email";
    public const string Telefon = "telefon";                // +90 5xx xxx xx xx
    public const string SaglikYardimi = "saglikYardimi";    // seçeneğin tam metni

    // Staj bilgileri
    public const string Yariyil = "yariyil";                // Güz | Bahar | Yaz
    public const string StajBaslangic = "stajBaslangic";    // yyyy-MM-dd
    public const string StajBitis = "stajBitis";            // yyyy-MM-dd
    public const string StajGunleri = "stajGunleri";        // PZT,SAL,CAR,PER,CUM,CMT,PAZ
    public const string StajGunSayisi = "stajGunSayisi";
    public const string Yurtdisi = "yurtdisi";              // E | H
    public const string HaftaSonuCalisiliyor = "haftaSonuCalisiliyor"; // E | H
    public const string UcretAliyor = "ucretAliyor";        // E | H

    // Staj yapılan yer
    public const string IsyeriAdi = "isyeriAdi";
    public const string HizmetAlani = "hizmetAlani";
    public const string IsyeriAdres = "isyeriAdres";
    public const string IsyeriTelefon = "isyeriTelefon";    // +90 xxx xxx xx xx
    public const string IsyeriFaks = "isyeriFaks";          // boş olabilir
    public const string IsyeriEmail = "isyeriEmail";
    public const string IsyeriWeb = "isyeriWeb";
    public const string CalisanSayisi = "calisanSayisi";
    public const string MuhendisSayisi = "muhendisSayisi";
    public const string MuhendisBolumu = "muhendisBolumu";  // mühendis sayısı 5'ten azsa

    // İşveren veya yetkili
    public const string IsverenAdSoyad = "isverenAdSoyad";
    public const string IsverenUnvan = "isverenUnvan";
    public const string IsverenEmail = "isverenEmail";
    public const string IsverenTelefon = "isverenTelefon";

    // Haftalık gün kodları (stajGunleri)
    public static readonly IReadOnlyList<string> Gunler = new[] { "PZT", "SAL", "CAR", "PER", "CUM", "CMT", "PAZ" };
}
