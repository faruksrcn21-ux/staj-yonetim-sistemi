using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using StajEvrak.Api.Comparison;

namespace StajEvrak.Api.GoogleForm;

// IHttpClientFactory ile yönetilen, SSRF korumalı (manuel yönlendirme denetimli) Google Form HTTP istemcisi.
public class GoogleFormHttpClient : IGoogleFormClient
{
    private const int MaxRedirects = 5;

    private static readonly Regex FormResponseActionRegex = new(
        @"<form\b[^>]*\baction=""[^""]*/formResponse""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] ConfirmationMarkers =
    [
        "freebirdFormviewerViewResponseConfirmationMessage",
        "freebirdFormviewerViewResponseConfirmContentContainer",
        "freebirdFormviewerViewResponseLinksContainer",
        "vHW8K",
        "Yanıtınız kaydedildi",
        "Your response has been recorded",
    ];

    private readonly HttpClient _http;
    private readonly GoogleFormUrlValidator _urlValidator;
    private readonly GoogleFormHtmlParser _parser;
    private readonly ILogger<GoogleFormHttpClient> _logger;

    public GoogleFormHttpClient(
        HttpClient http,
        GoogleFormUrlValidator urlValidator,
        GoogleFormHtmlParser parser,
        ILogger<GoogleFormHttpClient> logger)
    {
        _http = http;
        _urlValidator = urlValidator;
        _parser = parser;
        _logger = logger;
    }

    public async Task<GoogleFormFetchResult> FetchFormAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!_urlValidator.TryValidateInputUrl(url, out var currentUri, out var error))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, error!);

        try
        {
            for (var hop = 0; hop <= MaxRedirects; hop++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

                if (IsRedirect(response.StatusCode))
                {
                    var redirectResult = ResolveRedirect(currentUri!, response, out var nextUri);
                    if (redirectResult is not null)
                        return redirectResult;

                    currentUri = nextUri!;
                    continue;
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    _logger.LogWarning("Google Form GET {StatusCode} döndü.", (int)response.StatusCode);
                    return GoogleFormFetchResult.Fail(
                        GoogleFormFetchStatus.Unreachable,
                        GoogleFormUrlValidator.UnreachableMessage);
                }

                var html = await response.Content.ReadAsStringAsync(cancellationToken);
                return _parser.Parse(currentUri!, html);
            }

            return GoogleFormFetchResult.Fail(
                GoogleFormFetchStatus.Unreachable,
                GoogleFormUrlValidator.UnreachableMessage);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Google Form sayfasına erişilemedi.");
            return GoogleFormFetchResult.Fail(
                GoogleFormFetchStatus.Unreachable,
                GoogleFormUrlValidator.UnreachableMessage);
        }
    }

    public async Task<GoogleFormSubmitResult> SubmitAsync(
        GoogleFormDefinition form,
        IReadOnlyList<MatchedFormAnswer> answers,
        CancellationToken cancellationToken = default)
    {
        if (!_urlValidator.IsValidResponseUrl(form.ResponseUrl, out var responseUri))
            return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.InvalidUrlMessage);

        var pairs = BuildPayload(form, answers);

        try
        {
            using var content = new FormUrlEncodedContent(pairs);
            using var request = new HttpRequestMessage(HttpMethod.Post, responseUri) { Content = content };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

            // Yönlendirme varsa yalnızca güvenli Google hedeflerini değerlendir.
            if (IsRedirect(response.StatusCode))
            {
                var location = response.Headers.Location;
                if (location is null)
                    return GoogleFormSubmitResult.Fail("Google Form yanıtı doğrulanamadı.");

                var target = location.IsAbsoluteUri ? location : new Uri(responseUri!, location);

                if (_urlValidator.IsLoginRedirectTarget(target))
                    return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.LoginRequiredMessage);

                if (target.AbsolutePath.Contains("/closedform", StringComparison.OrdinalIgnoreCase))
                    return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.ClosedFormMessage);

                if (!_urlValidator.IsAllowedRedirectTarget(target))
                    return GoogleFormSubmitResult.Fail("Google Form yanıtı doğrulanamadı.");

                // Bazı akışlarda formResponse onay sayfasına yönlendirir; onay sayfasını doğrula.
                using var followReq = new HttpRequestMessage(HttpMethod.Get, target);
                using var followResp = await _http.SendAsync(followReq, HttpCompletionOption.ResponseContentRead, cancellationToken);
                if (followResp.StatusCode != HttpStatusCode.OK)
                    return GoogleFormSubmitResult.Fail("Google Form yanıtı doğrulanamadı.");

                var followHtml = await followResp.Content.ReadAsStringAsync(cancellationToken);
                return EvaluateSubmissionResponse(target, followHtml);
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning("Google Form POST {StatusCode} döndü.", (int)response.StatusCode);
                return GoogleFormSubmitResult.Fail("Google Form yanıtı kabul etmedi.");
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            return EvaluateSubmissionResponse(responseUri!, html);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Google Form gönderimi sırasında ağ veya zaman aşımı hatası oluştu.");
            return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.UnreachableMessage);
        }
    }

    private GoogleFormFetchResult? ResolveRedirect(Uri currentUri, HttpResponseMessage response, out Uri? nextUri)
    {
        nextUri = null;
        var location = response.Headers.Location;
        if (location is null)
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Unreachable, GoogleFormUrlValidator.UnreachableMessage);

        var candidate = location.IsAbsoluteUri ? location : new Uri(currentUri, location);

        if (_urlValidator.IsLoginRedirectTarget(candidate))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.LoginRequired, GoogleFormUrlValidator.LoginRequiredMessage);

        if (!_urlValidator.IsAllowedRedirectTarget(candidate))
        {
            _logger.LogWarning("SSRF koruması: izin verilmeyen yönlendirme hedefi reddedildi.");
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.InvalidUrl, GoogleFormUrlValidator.InvalidUrlMessage);
        }

        if (candidate.AbsolutePath.Contains("/closedform", StringComparison.OrdinalIgnoreCase))
            return GoogleFormFetchResult.Fail(GoogleFormFetchStatus.Closed, GoogleFormUrlValidator.ClosedFormMessage);

        nextUri = candidate;
        return null;
    }

    private static List<KeyValuePair<string, string>> BuildPayload(
        GoogleFormDefinition form,
        IReadOnlyList<MatchedFormAnswer> answers)
    {
        var pairs = new List<KeyValuePair<string, string>>();

        foreach (var answer in answers)
        {
            if (answer.QuestionType == GoogleFormQuestionType.Date
                && DateField.TryParse(answer.Value, out var date))
            {
                pairs.Add(new($"{answer.EntryKey}_year", date.Year.ToString(CultureInfo.InvariantCulture)));
                pairs.Add(new($"{answer.EntryKey}_month", date.Month.ToString(CultureInfo.InvariantCulture)));
                pairs.Add(new($"{answer.EntryKey}_day", date.Day.ToString(CultureInfo.InvariantCulture)));
                continue;
            }

            pairs.Add(new(answer.EntryKey, answer.Value));
        }

        foreach (var (key, value) in form.HiddenFields)
            pairs.Add(new(key, value));

        return pairs;
    }

    // Yanıtın gerçekten kaydedildiğini doğrular; emin olunmayan 200 cevaplarını başarı saymaz.
    internal static GoogleFormSubmitResult EvaluateSubmissionResponse(Uri finalUri, string html)
    {
        if (finalUri.Host.Equals("accounts.google.com", StringComparison.OrdinalIgnoreCase)
            || html.Contains("accounts.google.com/ServiceLogin", StringComparison.OrdinalIgnoreCase))
        {
            return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.LoginRequiredMessage);
        }

        if (finalUri.AbsolutePath.Contains("/closedform", StringComparison.OrdinalIgnoreCase)
            || html.Contains("freebirdFormviewerViewResponseClosedContent", StringComparison.OrdinalIgnoreCase))
        {
            return GoogleFormSubmitResult.Fail(GoogleFormUrlValidator.ClosedFormMessage);
        }

        // Google doğrulama hatasında aynı formResponse formunu yeniden çizer.
        if (FormResponseActionRegex.IsMatch(html))
            return GoogleFormSubmitResult.Fail("Google Form yanıtı doğrulama hatası nedeniyle kabul etmedi.");

        // Onay sayfası göstergelerinden en az biri bulunmalıdır.
        foreach (var marker in ConfirmationMarkers)
        {
            if (html.Contains(marker, StringComparison.OrdinalIgnoreCase))
                return GoogleFormSubmitResult.Success();
        }

        return GoogleFormSubmitResult.Fail("Google Form yanıt onayı doğrulanamadı.");
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
}
