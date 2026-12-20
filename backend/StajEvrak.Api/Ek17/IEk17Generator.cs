using System.Globalization;

namespace StajEvrak.Api.Ek17;

// Soyutlama: Ek-17 çıktısını üreten farklı biçimler (Excel, PDF vb.) bu arayüzü uygular.
// Çok biçimlilik: Ek17Service somut üreticiyi bilmeden bu arayüz üzerinden çalışır.
public interface IEk17Generator
{
    int MaxRowCount { get; }
    string ContentType { get; }
    string FileName { get; }
    byte[] Generate(IReadOnlyList<Ek17Row> rows);
}

// Kalıtım + Şablon Metot (Template Method): tüm Ek-17 üreticilerinin ortak kapasite,
// başlık biçimlendirme ve tarih kuralları burada kapsüllenir; biçime özgü üretim alt sınıfa bırakılır.
public abstract class Ek17DocumentGeneratorBase : IEk17Generator
{
    public const int DefaultMaxRowCount = 17;

    protected static readonly CultureInfo Turkish = new("tr-TR");

    private readonly Func<DateOnly> _todayProvider;

    protected Ek17DocumentGeneratorBase(Func<DateOnly>? todayProvider = null)
    {
        _todayProvider = todayProvider ?? (() => DateOnly.FromDateTime(DateTime.Today));
    }

    public virtual int MaxRowCount => DefaultMaxRowCount;
    public abstract string ContentType { get; }
    public abstract string FileName { get; }

    public byte[] Generate(IReadOnlyList<Ek17Row> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        if (rows.Count > MaxRowCount)
            throw new InvalidOperationException($"Ek-17 şablonu en fazla {MaxRowCount} satır destekler.");

        return Render(rows);
    }

    protected abstract byte[] Render(IReadOnlyList<Ek17Row> rows);

    protected string FormatToday() =>
        _todayProvider().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    // "Yazılım Mühendisliği" -> "KOCAELİ ÜNİVERSİTESİ YAZILIM MÜHENDİSLİĞİ BÖLÜMÜ"
    // "MÜHENDİSLİĞİ" veya "BÖLÜMÜ" kelimelerinin yinelenmesini önler.
    protected static string FormatDepartmentHeader(string department)
    {
        var upper = department.Trim().ToUpper(Turkish);

        if (upper.EndsWith(" BÖLÜMÜ", StringComparison.Ordinal))
            upper = upper[..^" BÖLÜMÜ".Length].TrimEnd();

        if (upper.EndsWith(" MÜHENDİSLİĞİ", StringComparison.Ordinal))
            upper = upper[..^" MÜHENDİSLİĞİ".Length].TrimEnd();

        return $"KOCAELİ ÜNİVERSİTESİ {upper} MÜHENDİSLİĞİ BÖLÜMÜ";
    }
}
