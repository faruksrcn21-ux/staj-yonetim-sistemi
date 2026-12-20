using StajEvrak.Api.Ek17;

namespace StajEvrak.Api.Extensions;

// Ek-17 modülünün bağımlılık kayıtları. Program.cs'ten tek satırla çağrılır.
public static class Ek17Extensions
{
    public static IServiceCollection AddEk17Module(this IServiceCollection services)
    {
        services.AddSingleton<Ek17RowMapper>();
        services.AddSingleton<IEk17Generator, Ek17ExcelGenerator>();
        services.AddScoped<Ek17Service>();
        return services;
    }
}
