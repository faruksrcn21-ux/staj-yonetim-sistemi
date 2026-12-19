namespace StajEvrak.Api.StajGunleri;

public sealed record Tatil(DateOnly Tarih, string Ad);

// GunSayisi: seçilen haftalık günlerden resmi tatiller çıkarıldıktan sonra kalan staj günü.
// Tatiller: seçilen bir güne denk geldiği için sayılmayan tatiller.
// BilinmeyenYillar: dini bayram tarihleri listede olmayan yıllar (hesap eksik olabilir).
public sealed record StajGunuSonucu(int GunSayisi, IReadOnlyList<Tatil> Tatiller, IReadOnlyList<int> BilinmeyenYillar);

// Doküman 6.3: öğrenci haftalık staj günlerini ve tarih aralığını seçer; sistem aralıktaki staj
// günlerini hesaplar, resmi tatilleri çıkarır.
public static class StajGunuHesaplayici
{
    // Ek16Keys.StajGunleri biçimi: "PZT,SAL,CAR,PER,CUM,CMT,PAZ" içinden virgülle.
    private static readonly Dictionary<string, DayOfWeek> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PZT"] = DayOfWeek.Monday, ["SAL"] = DayOfWeek.Tuesday, ["CAR"] = DayOfWeek.Wednesday,
        ["PER"] = DayOfWeek.Thursday, ["CUM"] = DayOfWeek.Friday, ["CMT"] = DayOfWeek.Saturday,
        ["PAZ"] = DayOfWeek.Sunday,
    };

    // Bir staj bir öğretim yılını aşamaz; daha uzun aralık yanlış girilmiş tarihtir.
    public const int MaxRangeDays = 366;

    public static bool TryParseDays(string? codes, out HashSet<DayOfWeek> days, out string? error)
    {
        days = new HashSet<DayOfWeek>();
        error = null;
        foreach (var code in (codes ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Codes.TryGetValue(code, out var day))
            {
                error = $"Tanınmayan gün: {code}. Kullanılabilecekler: {string.Join(", ", Codes.Keys)}.";
                return false;
            }
            days.Add(day);
        }
        if (days.Count == 0)
        {
            error = "Haftalık staj günleri seçilmemiş.";
            return false;
        }
        return true;
    }

    public static StajGunuSonucu Hesapla(DateOnly baslangic, DateOnly bitis, IReadOnlySet<DayOfWeek> gunler)
    {
        if (bitis < baslangic)
            throw new ArgumentException("Bitiş tarihi başlangıçtan önce olamaz.");
        if (bitis.DayNumber - baslangic.DayNumber > MaxRangeDays)
            throw new ArgumentException($"Tarih aralığı {MaxRangeDays} günden uzun olamaz.");

        var count = 0;
        var holidays = new List<Tatil>();
        for (var day = baslangic; day <= bitis; day = day.AddDays(1))
        {
            if (!gunler.Contains(day.DayOfWeek))
                continue;
            var holiday = ResmiTatiller.NameOf(day);
            if (holiday is null)
                count++;
            else
                holidays.Add(new Tatil(day, holiday));
        }

        var unknownYears = Enumerable.Range(baslangic.Year, bitis.Year - baslangic.Year + 1)
            .Where(y => !ResmiTatiller.IsKnownYear(y)).ToList();
        return new StajGunuSonucu(count, holidays, unknownYears);
    }
}
