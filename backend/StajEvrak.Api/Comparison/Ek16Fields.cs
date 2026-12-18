using StajEvrak.Api.Models;

namespace StajEvrak.Api.Comparison;

// Veri setindeki 12 sütun; anahtarlar frontend'deki form alanlarıyla aynıdır.
// Etiketler KOÜ Ek-16 "Staj Kabul Formu"ndaki yazılışlardır.
public static class Ek16Fields
{
    public static readonly Ek16Field TcNo = new DigitsField("tcNo", "TC kimlik no",
        "t.c. kimlik no", "tc kimlik no", "t.c. kimlik numarası", "tc kimlik numarası", "yabancı kimlik no", "kimlik no");
    public static readonly Ek16Field Nationality = new TextField("uyruk", "Uyruk", "uyruğu", "uyruk");
    public static readonly Ek16Field Email = new EmailField("email", "E-posta",
        "e-posta adresi", "e-posta", "eposta", "e-mail", "email");
    public static readonly Ek16Field Phone = new PhoneField("telefon", "Telefon no",
        "cep telefonu", "telefon no", "telefon numarası", "telefon", "gsm");

    public static readonly IReadOnlyList<Ek16Field> All = new[]
    {
        new TextField("adSoyad", "Ad soyad", "adı soyadı", "ad soyad", "adı ve soyadı"),
        TcNo,
        Nationality,
        new DigitsField("ogrenciNo", "Öğrenci no", "öğrenci numarası", "öğrenci no"),
        new DateField("dogumTarihi", "Doğum tarihi", "doğum tarihi"),
        new TextField("adres", "Adres", "ikametgâh adresi", "ikametgah adresi", "ikamet adresi", "adres"),
        new TextField("bolum", "Bölüm", "bölümü", "bölüm"),
        new AcademicYearField("teslimYili", "Öğretim yılı",
            "öğretim yılı", "eğitim öğretim yılı", "teslim yılı"),
        new DigitsField("eskiStajGun", "Önceki staj gün sayısı",
            "daha önce yaptığı staj gün sayısı", "daha önce yapılan staj gün sayısı", "önceki staj gün sayısı"),
        Email,
        Phone,
        new HealthStatusField("saglikYardimi", "Sağlık yardım statüsü",
            "sağlık yardım statüsü", "sağlık yardımı statüsü"),
    };

    // "STAJ YAPILAN YERİN" bölümü. Veri setinde karşılığı yok; kurallar ve elle girilenle karşılaştırma için okunur.
    public static readonly IReadOnlyList<Ek16Field> Workplace = new Ek16Field[]
    {
        new TextField(Ek16Keys.IsyeriAdi, "Staj yeri adı", "adı", "adi"),
        new YesNoField(Ek16Keys.Yurtdisi, "Yurt dışı stajı", "yurtdışı stajı mı", "yurtdışı stajımı", "yurt dışı stajı mı"),
        new TextField(Ek16Keys.HizmetAlani, "Hizmet alanı", "hizmet alanı"),
        new DateField(Ek16Keys.StajBaslangic, "Staj başlama tarihi", "staj başlama tarihi", "staj başlangıç tarihi"),
        new PhoneField(Ek16Keys.IsyeriTelefon, "Staj yeri telefon", "telefon no", "telefon"),
        new DateField(Ek16Keys.StajBitis, "Staj bitiş tarihi", "staj bitiş tarihi"),
        new PhoneField(Ek16Keys.IsyeriFaks, "Staj yeri faks", "faks no", "faks"),
        new DigitsField(Ek16Keys.StajGunSayisi, "Staj gün sayısı", "staj gün sayısı"),
        new EmailField(Ek16Keys.IsyeriEmail, "Staj yeri e-posta", "e-posta adresi", "e-posta"),
        new YesNoField(Ek16Keys.HaftaSonuCalisiliyor, "Hafta sonu çalışılıyor mu", "hafta sonu çalışılıyor mu"),
        new TextField(Ek16Keys.IsyeriWeb, "Web adresi", "web adresi"),
        new DigitsField(Ek16Keys.CalisanSayisi, "Çalışan sayısı", "çalışan sayısı"),
        new DigitsField(Ek16Keys.MuhendisSayisi, "Mühendis sayısı", "mühendis sayısı"),
        new YesNoField(Ek16Keys.UcretAliyor, "Ücret alıyor mu", "ücret alıyor mu"),
        new TextField(Ek16Keys.IsyeriAdres, "Staj yeri adresi", "adres bilgisi", "adres"),
    };

    // "İŞVEREN VEYA YETKİLİNİN" bölümü.
    public static readonly IReadOnlyList<Ek16Field> Employer = new Ek16Field[]
    {
        new TextField(Ek16Keys.IsverenAdSoyad, "İşveren adı soyadı", "adı soyadı", "ad soyad"),
        new TextField(Ek16Keys.IsverenUnvan, "İşveren görevi / unvanı", "görev unvanı", "görevi unvanı", "unvanı"),
        new EmailField(Ek16Keys.IsverenEmail, "İşveren e-posta", "e-posta adresi", "e-posta"),
        new PhoneField(Ek16Keys.IsverenTelefon, "İşveren telefon", "telefon no", "telefon"),
    };

    // Ek-16'da iki alan tek hücrede durur; değer "/" işaretinden bölünür.
    public static readonly IReadOnlyList<(string Label, Ek16Field[] Fields)> Combined = new[]
    {
        ("t.c. kimlik no / uyruğu", new[] { TcNo, Nationality }),
        ("e-posta adresi / telefon no", new[] { Email, Phone }),
    };

    public static Dictionary<string, string> FromDataset(AdminTestDataset d) => new()
    {
        ["adSoyad"] = d.FullName,
        ["tcNo"] = d.TcNo,
        ["uyruk"] = d.Nationality,
        ["ogrenciNo"] = d.StudentNo,
        ["dogumTarihi"] = d.BirthDate.ToString("yyyy-MM-dd"),
        ["adres"] = d.Address,
        ["bolum"] = d.Department,
        ["teslimYili"] = d.SubmissionYear,
        ["eskiStajGun"] = d.PreviousInternshipDays.ToString(),
        ["email"] = d.Email,
        ["telefon"] = d.Phone,
        ["saglikYardimi"] = d.HealthInsuranceStatus,
    };
}
