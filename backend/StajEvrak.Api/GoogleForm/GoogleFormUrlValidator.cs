using System.Text.RegularExpressions;

namespace StajEvrak.Api.GoogleForm;

// SSRF koruması ve Google Form URL biçimi doğrulaması.
// Sunucunun yalnızca docs.google.com ve forms.gle hostlarına HTTPS isteği atmasını garanti eder.
public class GoogleFormUrlValidator
{
    public const string InvalidUrlMessage = "Geçerli bir Google Form adresi girin.";
    public const string UnreachableMessage = "Forma erişilemedi.";
    public const string LoginRequiredMessage = "Bu form giriş gerektiriyor; herkese açık bir form kullanın.";
    public const string ClosedFormMessage = "Bu form artık yanıt kabul etmiyor.";

    private const string DocsGoogleHost = "docs.google.com";
    private const string FormsGleHost = "forms.gle";
    private const string AccountsGoogleHost = "accounts.google.com";

    // /forms/d/e/{id}/viewform (veya /forms/d/e/{id}) ya da /forms/d/{id}/...
    private static readonly Regex DocsFormPathRegex = new(
        @"^/forms/d/(?:e/[A-Za-z0-9_-]+(?:/(?:viewform|formResponse|closedform)?)?|[A-Za-z0-9_-]+(?:/.*)?)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FormsGlePathRegex = new(
        @"^/[A-Za-z0-9_-]+/?$",
        RegexOptions.Compiled);

    private static readonly Regex ResponsePathRegex = new(
        @"^/forms/d/(?:e/)?[A-Za-z0-9_-]+/formResponse$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Kullanıcı girdisinden gelen başlangıç adresini doğrular.
    public bool TryValidateInputUrl(string? rawUrl, out Uri? validatedUri, out string? errorMessage)
    {
        validatedUri = null;
        errorMessage = InvalidUrlMessage;

        if (string.IsNullOrWhiteSpace(rawUrl))
            return false;

        var trimmed = rawUrl.Trim();
        if (trimmed.Length > 500)
            return false;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return false;

        if (!IsSafeHttpsUri(uri))
            return false;

        if (uri.AbsolutePath.Contains("..", StringComparison.Ordinal))
            return false;

        if (IsDocsGoogleHost(uri) && DocsFormPathRegex.IsMatch(uri.AbsolutePath))
        {
            validatedUri = uri;
            errorMessage = null;
            return true;
        }

        if (IsFormsGleHost(uri) && FormsGlePathRegex.IsMatch(uri.AbsolutePath))
        {
            validatedUri = uri;
            errorMessage = null;
            return true;
        }

        return false;
    }

    // Yönlendirme (3xx) hedefinin izin verilen hostlardan biri olduğunu doğrular (SSRF koruması).
    public bool IsAllowedRedirectTarget(Uri uri) =>
        IsSafeHttpsUri(uri)
        && !uri.AbsolutePath.Contains("..", StringComparison.Ordinal)
        && (IsDocsGoogleHost(uri) || IsFormsGleHost(uri));

    // Giriş ekranına yönlendirme kontrolü (accounts.google.com).
    public bool IsLoginRedirectTarget(Uri uri) =>
        uri.Host.Equals(AccountsGoogleHost, StringComparison.OrdinalIgnoreCase);

    // Yanıt POST edilecek adresin mutlaka docs.google.com formResponse adresi olduğunu doğrular.
    public bool IsValidResponseUrl(string? url, out Uri? responseUri)
    {
        responseUri = null;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        if (!IsSafeHttpsUri(uri) || !IsDocsGoogleHost(uri))
            return false;

        if (!ResponsePathRegex.IsMatch(uri.AbsolutePath))
            return false;

        responseUri = uri;
        return true;
    }

    private static bool IsSafeHttpsUri(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo);

    private static bool IsDocsGoogleHost(Uri uri) =>
        uri.Host.Equals(DocsGoogleHost, StringComparison.OrdinalIgnoreCase);

    private static bool IsFormsGleHost(Uri uri) =>
        uri.Host.Equals(FormsGleHost, StringComparison.OrdinalIgnoreCase);
}
