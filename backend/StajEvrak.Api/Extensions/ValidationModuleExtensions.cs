using StajEvrak.Api.Validation;

namespace StajEvrak.Api.Extensions;

public static class ValidationModuleExtensions
{
    // IValidationRule'u uygulayan her somut sınıf kendiliğinden kaydedilir;
    // yeni kural eklemek için sadece sınıfı yazmak yeterlidir.
    public static IServiceCollection AddValidationModule(this IServiceCollection services)
    {
        var ruleTypes = typeof(IValidationRule).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IValidationRule).IsAssignableFrom(t))
            .OrderBy(t => t.Name);

        foreach (var type in ruleTypes)
            services.AddScoped(typeof(IValidationRule), type);

        services.AddScoped<ValidationEngine>();
        return services;
    }
}
