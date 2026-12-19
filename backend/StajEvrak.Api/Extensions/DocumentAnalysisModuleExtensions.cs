using StajEvrak.Api.Processing;

namespace StajEvrak.Api.Extensions;

public static class DocumentAnalysisModuleExtensions
{
    // Yüklenen belgeler arka planda analiz edilir (sıra + işçi).
    public static IServiceCollection AddDocumentAnalysisModule(this IServiceCollection services)
    {
        services.AddSingleton<DocumentAnalysisQueue>();
        services.AddScoped<DocumentAnalyzer>();
        services.AddHostedService<DocumentAnalysisWorker>();
        return services;
    }
}
