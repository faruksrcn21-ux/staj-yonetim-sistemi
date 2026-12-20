using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace StajEvrak.Api.GoogleForm;

// Google Form HTML sayfasından FB_PUBLIC_LOAD_DATA_, formResponse adresi ve gizli alanları ayrıştırır.
// Gerçek form verisine göre (data[1][1] sorular, data[1][8] başlık, data[14] form yolu) çalışır.
public class GoogleFormHtmlParser
{
    private const string PublicLoadDataMarker = "FB_PUBLIC_LOAD_DATA_";

    private static readonly Regex FormActionRegex = new(
        @"<form\b[^>]*\baction=""([^""]+)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HiddenInputRegex = new(
        @"<input\b[^>]*\btype=""hidden""[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NameAttrRegex = new(
        @"\bname=""([^""]+)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ValueAttrRegex = new(
        @"\bvalue=""([^""]*)""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly HashSet<string> ForwardedHiddenFields = new(StringComparer.Ordinal)
    {
        "fvv",
        "pageHistory",
        "fbzx",
    };

    private readonly GoogleFormUrlValidator _urlValidator;

    public GoogleFormHtmlParser(GoogleFormUrlValidator urlValidator) =>
        _urlValidator = urlValidator;

    public GoogleFormFetchResult Parse(Uri finalUri, string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Unreachable, GoogleFormUrlValidator.UnreachableMessage);

        if (IsLoginHtml(finalUri, html))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.LoginRequired, GoogleFormUrlValidator.LoginRequiredMessage);

        if (IsClosedForm(finalUri, html))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Closed, GoogleFormUrlValidator.ClosedFormMessage);

        var jsonPayload = ExtractPublicLoadDataJson(html);
        if (jsonPayload is null)
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, GoogleFormUrlValidator.InvalidUrlMessage);

        try
        {
            using var doc = JsonDocument.Parse(jsonPayload);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2)
                return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, GoogleFormUrlValidator.InvalidUrlMessage);

            var formMeta = root[1];
            if (formMeta.ValueKind != JsonValueKind.Array)
            {
                // Yanıt kabul etmeyen kapalı formlarda formMeta/sorular null olabilir.
                return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Closed, GoogleFormUrlValidator.ClosedFormMessage);
            }

            var title = formMeta.GetArrayLength() > 8 && formMeta[8].ValueKind == JsonValueKind.String
                ? formMeta[8].GetString() ?? string.Empty
                : string.Empty;

            var questions = ParseQuestions(formMeta);
            if (questions.Count == 0)
            {
                return HasFormResponseAction(html)
                    ? GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, GoogleFormUrlValidator.InvalidUrlMessage)
                    : GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Closed, GoogleFormUrlValidator.ClosedFormMessage);
            }

            var responseUrl = ResolveResponseUrl(finalUri, html, root);
            if (responseUrl is null)
                return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Closed, GoogleFormUrlValidator.ClosedFormMessage);

            var hiddenFields = ExtractHiddenFields(html);
            var definition = new GoogleFormDefinition(
                finalUri.ToString(),
                responseUrl,
                title,
                questions,
                hiddenFields);

            return GoogleFormFetchResult.Success(definition);
        }
        catch (JsonException)
        {
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, GoogleFormUrlValidator.InvalidUrlMessage);
        }
    }

    private static List<GoogleFormQuestion> ParseQuestions(JsonElement formMeta)
    {
        var questions = new List<GoogleFormQuestion>();

        if (formMeta.GetArrayLength() <= 1 || formMeta[1].ValueKind != JsonValueKind.Array)
            return questions;

        foreach (var item in formMeta[1].EnumerateArray())
        {
            // Gerçek yapı: [itemId, title, description, typeCode, [[entryId, options, required, ...]], ...]
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() < 5)
                continue;

            var title = item[1].ValueKind == JsonValueKind.String ? item[1].GetString() ?? string.Empty : string.Empty;
            var typeCode = item[3].ValueKind == JsonValueKind.Number && item[3].TryGetInt32(out var t) ? t : -1;
            var questionType = MapQuestionType(typeCode);

            var entries = item[4];
            if (entries.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var entry in entries.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Array || entry.GetArrayLength() < 1)
                    continue;

                if (entry[0].ValueKind != JsonValueKind.Number || !entry[0].TryGetInt64(out var entryId))
                    continue;

                var options = ParseOptions(entry);
                var isRequired = entry.GetArrayLength() > 2
                    && entry[2].ValueKind == JsonValueKind.Number
                    && entry[2].TryGetInt32(out var req)
                    && req == 1;

                questions.Add(new GoogleFormQuestion(
                    EntryKey: $"entry.{entryId}",
                    Title: title.Trim(),
                    Type: questionType,
                    IsRequired: isRequired,
                    Options: options));
            }
        }

        return questions;
    }

    private static List<string> ParseOptions(JsonElement entry)
    {
        var options = new List<string>();
        if (entry.GetArrayLength() <= 1 || entry[1].ValueKind != JsonValueKind.Array)
            return options;

        foreach (var opt in entry[1].EnumerateArray())
        {
            // Seçenek yapısı: ["Evet", null, null, null, 0] ("Diğer" seçeneğinde opt[0] null/boş olabilir).
            if (opt.ValueKind != JsonValueKind.Array || opt.GetArrayLength() == 0)
                continue;

            if (opt[0].ValueKind == JsonValueKind.String)
            {
                var text = opt[0].GetString();
                if (!string.IsNullOrWhiteSpace(text))
                    options.Add(text.Trim());
            }
        }

        return options;
    }

    private string? ResolveResponseUrl(Uri finalUri, string html, JsonElement root)
    {
        // 1. Öncelik: HTML <form action=".../formResponse">
        var match = FormActionRegex.Match(html);
        if (match.Success)
        {
            var actionUrl = WebUtility.HtmlDecode(match.Groups[1].Value);
            if (_urlValidator.IsValidResponseUrl(actionUrl, out var validAction))
                return validAction!.ToString();
        }

        // 2. Yedek: FB_PUBLIC_LOAD_DATA_[14] içindeki "e/1FAIpQL..." genel form yolu
        if (root.GetArrayLength() > 14 && root[14].ValueKind == JsonValueKind.String)
        {
            var publicPath = root[14].GetString()?.Trim('/');
            if (!string.IsNullOrWhiteSpace(publicPath))
            {
                var candidate = $"https://docs.google.com/forms/d/{publicPath}/formResponse";
                if (_urlValidator.IsValidResponseUrl(candidate, out var validCandidate))
                    return validCandidate!.ToString();
            }
        }

        // 3. Yedek: finalUri'deki /viewform yerine /formResponse
        var fallback = Regex.Replace(
            finalUri.GetLeftPart(UriPartial.Path).TrimEnd('/'),
            @"/viewform$",
            string.Empty,
            RegexOptions.IgnoreCase) + "/formResponse";

        return _urlValidator.IsValidResponseUrl(fallback, out var validFallback)
            ? validFallback!.ToString()
            : null;
    }

    private static Dictionary<string, string> ExtractHiddenFields(string html)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match input in HiddenInputRegex.Matches(html))
        {
            var tag = input.Value;
            var nameMatch = NameAttrRegex.Match(tag);
            if (!nameMatch.Success)
                continue;

            var name = nameMatch.Groups[1].Value;
            if (!ForwardedHiddenFields.Contains(name))
                continue;

            var valueMatch = ValueAttrRegex.Match(tag);
            if (valueMatch.Success)
                fields[name] = WebUtility.HtmlDecode(valueMatch.Groups[1].Value);
        }

        return fields;
    }

    private static bool IsLoginHtml(Uri finalUri, string html) =>
        finalUri.Host.Equals("accounts.google.com", StringComparison.OrdinalIgnoreCase)
        || html.Contains("accounts.google.com/ServiceLogin", StringComparison.OrdinalIgnoreCase);

    private static bool IsClosedForm(Uri finalUri, string html) =>
        finalUri.AbsolutePath.Contains("/closedform", StringComparison.OrdinalIgnoreCase)
        || html.Contains("freebirdFormviewerViewResponseClosedContent", StringComparison.OrdinalIgnoreCase)
        || (html.Contains("/closedform", StringComparison.OrdinalIgnoreCase) && !HasFormResponseAction(html));

    private static bool HasFormResponseAction(string html)
    {
        var match = FormActionRegex.Match(html);
        return match.Success && match.Groups[1].Value.Contains("/formResponse", StringComparison.OrdinalIgnoreCase);
    }

    // Metin sabitlerini ve kaçış karakterlerini dikkate alarak FB_PUBLIC_LOAD_DATA_ JSON dizisini çıkarır.
    internal static string? ExtractPublicLoadDataJson(string html)
    {
        var markerIndex = html.IndexOf(PublicLoadDataMarker, StringComparison.Ordinal);
        if (markerIndex < 0)
            return null;

        var startIndex = html.IndexOf('[', markerIndex + PublicLoadDataMarker.Length);
        if (startIndex < 0)
            return null;

        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var i = startIndex; i < html.Length; i++)
        {
            var ch = html[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (ch == '\\')
                {
                    escaped = true;
                }
                else if (ch == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (ch == '"')
            {
                inString = true;
            }
            else if (ch == '[')
            {
                depth++;
            }
            else if (ch == ']')
            {
                depth--;
                if (depth == 0)
                    return html[startIndex..(i + 1)];
            }
        }

        return null;
    }

    private static GoogleFormQuestionType MapQuestionType(int code) => code switch
    {
        0 => GoogleFormQuestionType.ShortAnswer,
        1 => GoogleFormQuestionType.Paragraph,
        2 => GoogleFormQuestionType.MultipleChoice,
        3 => GoogleFormQuestionType.Dropdown,
        4 => GoogleFormQuestionType.Checkboxes,
        5 => GoogleFormQuestionType.LinearScale,
        7 => GoogleFormQuestionType.Grid,
        9 => GoogleFormQuestionType.Date,
        10 => GoogleFormQuestionType.Time,
        _ => GoogleFormQuestionType.Unknown,
    };
}
