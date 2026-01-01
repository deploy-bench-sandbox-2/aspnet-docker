using System.Reflection;
using System.Text.RegularExpressions;
using Npgsql;

namespace BookingsApi;

public static class Database
{
    public const string ExpectedMigration = "002";

    public static string ConnectionString()
    {
        var raw = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "Host=localhost;Port=5432;Username=postgres;Database=postgres;Timeout=3;Command Timeout=5";
        }
        var uri = new Uri(Regex.Replace(raw, "^postgresql://", "postgres://"));
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            Timeout = 3,
            CommandTimeout = 5
        };
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var sslmode = query["sslmode"];
        if (!string.IsNullOrEmpty(sslmode) && Enum.TryParse<SslMode>(sslmode.Replace("-", ""), true, out var mode))
        {
            builder.SslMode = mode;
        }
        return builder.ConnectionString;
    }

    public static async Task MigrateAsync(NpgsqlDataSource source)
    {
        await using var connection = await source.OpenConnectionAsync();
        await using (var create = new NpgsqlCommand(
            "CREATE TABLE IF NOT EXISTS schema_migrations (version TEXT PRIMARY KEY, applied_at TIMESTAMPTZ NOT NULL DEFAULT now())",
            connection))
        {
            await create.ExecuteNonQueryAsync();
        }
        var applied = new HashSet<string>();
        await using (var list = new NpgsqlCommand("SELECT version FROM schema_migrations", connection))
        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                applied.Add(reader.GetString(0));
            }
        }
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".sql"))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        var count = 0;
        foreach (var name in names)
        {
            var version = Regex.Match(name, @"(\d{3})_[^.]*\.sql$").Groups[1].Value;
            if (applied.Contains(version))
            {
                continue;
            }
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var sql = new StreamReader(stream);
            var text = await sql.ReadToEndAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using (var apply = new NpgsqlCommand(text, connection, transaction))
            {
                await apply.ExecuteNonQueryAsync();
            }
            await using (var record = new NpgsqlCommand("INSERT INTO schema_migrations (version) VALUES (@v)", connection, transaction))
            {
                record.Parameters.AddWithValue("v", version);
                await record.ExecuteNonQueryAsync();
            }
            await transaction.CommitAsync();
            Console.WriteLine($"applied {version}");
            count++;
        }
        Console.WriteLine($"migrations applied: {count}");
    }
}
