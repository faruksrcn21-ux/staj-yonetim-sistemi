using System.Text.Json;
using StajEvrak.Api.Comparison;
using StajEvrak.Api.Ek17;
using StajEvrak.Api.Models;
using StajEvrak.Api.Validation;

namespace StajEvrak.Api.GoogleForm;

// Eşleştirme sonucu: ya tüm zorunlu sorular karşılandı ya da eksik zorunlu soru bildirilir.
public sealed record GoogleFormMatchResult(
    IReadOnlyList<MatchedFormAnswer> Answers,
    string? MissingRequiredQuestionTitle)
{
    public bool IsSuccess => MissingRequiredQuestionTitle is null;
}

// Soyutlama + Kalıtım: her Ek-16/Ek-17 veri alanı kendi değer çıkarma ve seçenek eşleştirme kuralını tanımlar.
// Çok biçimlilik: GoogleFormAnswerMatcher somut alt sınıfları bilmeden ResolveForQuestion() çağırır.
public abstract class GoogleFormFieldMatcher
{
    public string FieldName { get; }
    public IReadOnlyList<string> Synonyms { get; }

    protected GoogleFormFieldMatcher(string fieldName, params string[] synonyms)
    {
        FieldName = fieldName;
        Synonyms = synonyms;
    }

    public abstract string? ExtractValue(Ek17Row row, ValidationContext context);

    public virtual string? ResolveForQuestion(GoogleFormQuestion question, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        var trimmed = rawValue.Trim();
        if (!question.HasChoices)
            return trimmed;

        // Seçenekli sorularda tam metin eşleşmesi aranır.
        var target = NormalizeCompact(trimmed);
        return question.Options.FirstOrDefault(opt => NormalizeCompact(opt) == target);
    }

    // Başlık ile eşanlamlılar arasında en özgül (en uzun) eşleşme puanını döndürür; eşleşme yoksa 0.
    public int MatchSpecificity(string spacedTitle, string compactTitle, HashSet<string> titleTokens)
    {
        var bestScore = 0;

        foreach (var synonym in Synonyms)
        {
            var spacedSyn = Ek16Field.Simplify(synonym);
            var compactSyn = spacedSyn.Replace(" ", string.Empty);
            if (compactSyn.Length == 0)
                continue;

            bool matched;
            if (compactSyn.Length <= 2)
            {
                // "ad" / "tc" gibi 2 karakterli eşanlamlılar "adres" vb. kelimelere yanlış eşleşmesin.
                matched = titleTokens.Contains(compactSyn)
                    || (spacedSyn.Contains(' ') && $" {spacedTitle} ".Contains($" {spacedSyn} ", StringComparison.Ordinal));
            }
            else
            {
                matched = compactTitle.Contains(compactSyn, StringComparison.Ordinal);
            }

            if (matched && compactSyn.Length > bestScore)
                bestScore = compactSyn.Length;
        }

        return bestScore;
    }

    protected static string NormalizeCompact(string text) =>
        Ek16Field.Simplify(text).Replace(" ", string.Empty);
}

// Metin alanları için genel eşleyici.
public sealed class SimpleFormFieldMatcher : GoogleFormFieldMatcher
{
    private readonly Func<Ek17Row, ValidationContext, string?> _extractor;

    public SimpleFormFieldMatcher(
        string fieldName,
        Func<Ek17Row, ValidationContext, string?> extractor,
        params string[] synonyms)
        : base(fieldName, synonyms)
    {
        _extractor = extractor;
    }

    public override string? ExtractValue(Ek17Row row, ValidationContext context) =>
        _extractor(row, context);
}

// Sağlık yardım statüsü: metin sorusunda 1-6 kodu, seçenekli soruda tam metin veya 1-6 karşılığı eşleştirilir.
public sealed class HealthStatusFormFieldMatcher : GoogleFormFieldMatcher
{
    private static readonly HealthStatusField HealthField =
        Ek16Fields.All.OfType<HealthStatusField>().First();

    public HealthStatusFormFieldMatcher()
        : base("Sağlık Yardım Statüsü", "sağlık")
    {
    }

    public override string? ExtractValue(Ek17Row row, ValidationContext context) =>
        row.HealthStatusCode;

    public override string? ResolveForQuestion(GoogleFormQuestion question, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        var code = rawValue.Trim();
        if (!question.HasChoices)
            return code;

        var fullText = int.TryParse(code, out var idx) && idx >= 1 && idx <= HealthStatusField.Options.Count
            ? HealthStatusField.Options[idx - 1]
            : null;

        // 1. Önce seçenek tam metniyle birebir eşleşme
        if (fullText is not null)
        {
            var normalizedFull = NormalizeCompact(fullText);
            var exactFull = question.Options.FirstOrDefault(opt => NormalizeCompact(opt) == normalizedFull);
            if (exactFull is not null)
                return exactFull;
        }

        // 2. Seçenek numarası veya HealthStatusField semantik eşleşmesi (1-6)
        var byCode = question.Options.FirstOrDefault(opt => NormalizeCompact(opt) == NormalizeCompact(code));
        if (byCode is not null)
            return byCode;

        return question.Options.FirstOrDefault(opt => HealthField.Matches(opt, fullText ?? code));
    }
}

// Yurtdışı sorusu: metin sorusunda E/H, seçenekli soruda Evet/Hayır veya E/H karşılığı eşleştirilir.
public sealed class YesNoFormFieldMatcher : GoogleFormFieldMatcher
{
    private static readonly YesNoField AbroadField =
        Ek16Fields.Workplace.OfType<YesNoField>().First(f => f.Key == Ek16Keys.Yurtdisi);

    public YesNoFormFieldMatcher()
        : base("Yurtdışı Stajı", "yurtdışı", "yurt dışı")
    {
    }

    public override string? ExtractValue(Ek17Row row, ValidationContext context) =>
        row.IsAbroad;

    public override string? ResolveForQuestion(GoogleFormQuestion question, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        var code = AbroadField.Clean(rawValue);
        if (string.IsNullOrEmpty(code))
            return null;

        if (!question.HasChoices)
            return code;

        // 1. Önce doğrudan E / H eşleşmesi
        var direct = question.Options.FirstOrDefault(opt => NormalizeCompact(opt) == NormalizeCompact(code));
        if (direct is not null)
            return direct;

        // 2. Evet / Hayır tam metin eşleşmesi
        var fullWord = code == "E" ? "evet" : "hayir";
        var byWord = question.Options.FirstOrDefault(opt => NormalizeCompact(opt) == fullWord);
        if (byWord is not null)
            return byWord;

        // 3. Seçenek metninin YesNoField ile temizlenmiş karşılığı (örn. "Evet (SGK öğrenciye ait)")
        return question.Options.FirstOrDefault(opt => AbroadField.Clean(opt) == code);
    }
}

// Belge verilerini (Ek17RowMapper + ValidationContext) Google Form sorularına başlık eşleştirmesiyle bağlar.
public class GoogleFormAnswerMatcher
{
    private readonly Ek17RowMapper _ek17RowMapper;
    private readonly IReadOnlyList<GoogleFormFieldMatcher> _matchers;

    public GoogleFormAnswerMatcher(Ek17RowMapper ek17RowMapper)
    {
        _ek17RowMapper = ek17RowMapper;
        _matchers =
        [
            new SimpleFormFieldMatcher("Adı", (row, _) => row.FirstName, "adı", "ad"),
            new SimpleFormFieldMatcher("Soyadı", (row, _) => row.LastName, "soyadı", "soyad"),
            new SimpleFormFieldMatcher("T.C. No / Uyruğu", (row, _) => row.TcNoCellValue, "t.c.", "tc", "kimlik", "uyruk", "uyruğ"),
            new SimpleFormFieldMatcher("Doğum Tarihi", (row, _) => row.BirthDate, "doğum"),
            new HealthStatusFormFieldMatcher(),
            new SimpleFormFieldMatcher("Staj Başlangıç", (row, _) => row.InternshipStartDate, "başlangıç", "başlama"),
            new SimpleFormFieldMatcher("Staj Bitiş", (row, _) => row.InternshipEndDate, "bitiş"),
            new SimpleFormFieldMatcher("Staj Yaptığı Gün Sayısı", (row, _) => row.InternshipDays, "gün sayısı", "staj yaptığı"),
            new SimpleFormFieldMatcher("Devam Etmediği Günler", (_, _) => null, "devam etmediği"),
            new YesNoFormFieldMatcher(),
            new SimpleFormFieldMatcher("İşletme Adı-Adresi", (row, _) => row.WorkplaceNameAndAddress, "işletme", "işyeri", "iş yeri"),
            new SimpleFormFieldMatcher("Öğrenci No", (_, ctx) => ctx.Value(Ek16Keys.OgrenciNo), "öğrenci no", "öğrenci numara"),
            new SimpleFormFieldMatcher("Telefon", (_, ctx) => ctx.Value(Ek16Keys.Telefon), "telefon"),
            new SimpleFormFieldMatcher("E-posta", (_, ctx) => ctx.Value(Ek16Keys.Email), "e-posta", "eposta", "mail"),
        ];
    }

    public GoogleFormMatchResult Match(Document document, GoogleFormDefinition form)
    {
        // Mevcut Ek17RowMapper yeniden kullanılır; ek alanlar (öğrenci no, telefon, e-posta) ValidationContext.Value ile okunur.
        var row = _ek17RowMapper.Map(document);
        var context = BuildValidationContext(document);

        var answers = new List<MatchedFormAnswer>();

        foreach (var question in form.Questions)
        {
            var matcher = FindBestMatcher(question.Title);
            string? resolved = null;

            if (matcher is not null)
            {
                var rawValue = matcher.ExtractValue(row, context);
                resolved = matcher.ResolveForQuestion(question, rawValue);
            }

            if (string.IsNullOrWhiteSpace(resolved))
            {
                if (question.IsRequired)
                    return new GoogleFormMatchResult([], question.Title);

                continue;
            }

            answers.Add(new MatchedFormAnswer(
                question.EntryKey,
                question.Title,
                question.Type,
                matcher!.FieldName,
                resolved));
        }

        return new GoogleFormMatchResult(answers, null);
    }

    private GoogleFormFieldMatcher? FindBestMatcher(string questionTitle)
    {
        var spacedTitle = Ek16Field.Simplify(questionTitle);
        if (string.IsNullOrEmpty(spacedTitle))
            return null;

        var compactTitle = spacedTitle.Replace(" ", string.Empty);
        var tokens = spacedTitle.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

        GoogleFormFieldMatcher? bestMatcher = null;
        var bestScore = 0;

        foreach (var matcher in _matchers)
        {
            var score = matcher.MatchSpecificity(spacedTitle, compactTitle, tokens);
            if (score > bestScore)
            {
                bestScore = score;
                bestMatcher = matcher;
            }
        }

        return bestMatcher;
    }

    private static ValidationContext BuildValidationContext(Document document)
    {
        var entered = ReadJsonFields(document.ManualFormData);
        var fromDocument = ReadJsonFields(document.ParsedData);
        return new ValidationContext(entered, fromDocument, null, null, document.UploadedAt);
    }

    private static Dictionary<string, string> ReadJsonFields(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            if (raw is null)
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in raw)
            {
                result[key] = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString() ?? string.Empty,
                    JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                    _ => value.ToString(),
                };
            }

            return result;
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
