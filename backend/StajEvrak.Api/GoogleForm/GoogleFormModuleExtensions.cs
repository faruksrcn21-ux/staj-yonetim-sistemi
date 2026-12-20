using StajEvrak.Api.GoogleForm;

namespace StajEvrak.Api.Extensions;

// Google Form modülünün bağımlılık kayıtları. Program.cs'ten tek satırla çağrılır.
public static class GoogleFormModuleExtensions
{
    public static IServiceCollection AddGoogleFormModule(this IServiceCollection services)
    {
        services.AddSingleton<GoogleFormUrlValidator>();
        services.AddSingleton<GoogleFormHtmlParser>();
        services.AddSingleton<GoogleFormAnswerMatcher>();

        // SSRF koruması için otomatik yönlendirme kapalıdır; yönlendirmeleri GoogleFormHttpClient doğrular.
        services.AddHttpClient<IGoogleFormClient, GoogleFormHttpClient>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; StajEvrak/1.0)");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
            });

        services.AddScoped<GoogleFormUrlService>();
        services.AddScoped<IGoogleFormSubmitter, GoogleFormSubmissionService>();
        return services;
    }
}
