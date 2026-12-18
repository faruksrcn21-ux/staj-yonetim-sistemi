using Microsoft.Data.Sqlite;

namespace StajEvrak.Api.Data;

// Veritabanı dosyası her zaman proje klasöründe (backend/StajEvrak.Api/stajevrak.db) tutulur.
// Bağlantı cümlesindeki göreli yol, uygulama hangi klasörden başlatılırsa başlatılsın
// .csproj'un bulunduğu klasöre göre tam yola çevrilir.
public static class DatabasePath
{
    public static string Resolve(string? connectionString, string contentRootPath)
    {
        var csb = new SqliteConnectionStringBuilder(connectionString ?? "Data Source=stajevrak.db");
        if (!Path.IsPathRooted(csb.DataSource))
            csb.DataSource = Path.GetFullPath(Path.Combine(ProjectDirectory ?? contentRootPath, csb.DataSource));
        return csb.ToString();
    }

    public static string FileOf(string connectionString) =>
        new SqliteConnectionStringBuilder(connectionString).DataSource;

    // .csproj'un bulunduğu klasör (backend/StajEvrak.Api); bulunamazsa null.
    public static string? ProjectDirectory { get; } = FindProjectDirectory();

    // bin/Debug/net10.0 klasöründen yukarı çıkarak .csproj'u arar.
    private static string? FindProjectDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (dir.EnumerateFiles("*.csproj").Any())
                return dir.FullName;
        }
        return null;
    }
}
