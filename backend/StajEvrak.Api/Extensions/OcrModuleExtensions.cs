using StajEvrak.Api.Ocr;

namespace StajEvrak.Api.Extensions;

public static class OcrModuleExtensions
{
    // Görüntü işleme API'sinin adresi appsettings.json'daki "Ocr" bölümündedir.
    public static IServiceCollection AddOcrModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OcrOptions>(configuration.GetSection(OcrOptions.SectionName));
        services.AddHttpClient<OcrServiceClient>();
        return services;
    }
}
