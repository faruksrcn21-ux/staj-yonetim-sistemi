namespace StajEvrak.Api.StajGunleri;

// Türkiye'deki tam gün resmi tatiller (2429 sayılı kanun). Staj günü hesabında bu günler sayılmaz.
// Ulusal bayramların tarihi sabittir, her yıl için hesaplanır. Dini bayramlar ay takvimine göre her yıl
// kaydığı için yıl yıl yazılır (Diyanet takvimi); listede olmayan yıl için IsKnownYear false döner.
// Arife günleri (ve 28 Ekim) öğleden sonra yarım gün tatildir; stajyer sabah çalıştığı için staj günü sayılır.
public static class ResmiTatiller
{
    private static readonly (int Month, int Day, string Name)[] National =
    {
        (1, 1, "Yılbaşı"),
        (4, 23, "Ulusal Egemenlik ve Çocuk Bayramı"),
        (5, 1, "Emek ve Dayanışma Günü"),
        (5, 19, "Atatürk'ü Anma, Gençlik ve Spor Bayramı"),
        (7, 15, "Demokrasi ve Milli Birlik Günü"),
        (8, 30, "Zafer Bayramı"),
        (10, 29, "Cumhuriyet Bayramı"),
    };

    // Yıl → Ramazan ve Kurban bayramlarının ilk günü
    private static readonly Dictionary<int, (DateOnly Ramazan, DateOnly Kurban)> Religious = new()
    {
        [2025] = (new DateOnly(2025, 3, 30), new DateOnly(2025, 6, 6)),
        [2026] = (new DateOnly(2026, 3, 20), new DateOnly(2026, 5, 27)),
        [2027] = (new DateOnly(2027, 3, 9), new DateOnly(2027, 5, 16)),
    };

    private const int RamazanDays = 3;
    private const int KurbanDays = 4;

    public static bool IsKnownYear(int year) => Religious.ContainsKey(year);

    // Tatilse adını döner, değilse null.
    public static string? NameOf(DateOnly date)
    {
        foreach (var (month, day, name) in National)
            if (date.Month == month && date.Day == day)
                return name;

        if (Religious.TryGetValue(date.Year, out var bayram))
        {
            if (date >= bayram.Ramazan && date < bayram.Ramazan.AddDays(RamazanDays))
                return "Ramazan Bayramı";
            if (date >= bayram.Kurban && date < bayram.Kurban.AddDays(KurbanDays))
                return "Kurban Bayramı";
        }
        return null;
    }
}
