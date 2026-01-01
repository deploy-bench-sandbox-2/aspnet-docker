using System.Text.RegularExpressions;
using Npgsql;

namespace BookingsApi;

public static class Health
{
    private static readonly Regex NoncePattern = new("^[A-Za-z0-9_-]{1,64}$");

    private static object Result(bool ok, string detail) => new { ok, detail };

    private static async Task<(bool Ok, object Result)> CheckDatabase(NpgsqlDataSource source)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            await using var command = source.CreateCommand("SELECT 1");
            var value = await command.ExecuteScalarAsync(cts.Token);
            var ok = value is 1;
            return (ok, Result(ok, "select 1"));
        }
        catch (Exception)
        {
            return (false, Result(false, "database unreachable"));
        }
    }

    private static async Task<(bool Ok, object Result)> CheckMigrations(NpgsqlDataSource source)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            await using var command = source.CreateCommand("SELECT max(version) FROM schema_migrations");
            var value = await command.ExecuteScalarAsync(cts.Token);
            var current = value is string text ? text : "none";
            var ok = current == Database.ExpectedMigration;
            return (ok, Result(ok, $"current {current}, expected {Database.ExpectedMigration}"));
        }
        catch (Exception)
        {
            return (false, Result(false, "migration state unavailable"));
        }
    }

    public static async Task<IResult> Handle(NpgsqlDataSource source, string? nonce)
    {
        if (nonce is not null && !NoncePattern.IsMatch(nonce))
        {
            return Results.Json(new { error = "invalid nonce" }, statusCode: 400);
        }
        var database = await CheckDatabase(source);
        var migrations = await CheckMigrations(source);
        var ok = database.Ok && migrations.Ok;
        var databaseResult = database.Result;
        var echoed = nonce;
        if (nonce is not null && ok)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                await using var write = source.CreateCommand(
                    "INSERT INTO health_probe (id, nonce, updated_at) VALUES (1, @n, now()) " +
                    "ON CONFLICT (id) DO UPDATE SET nonce = EXCLUDED.nonce, updated_at = now()");
                write.Parameters.AddWithValue("n", nonce);
                await write.ExecuteNonQueryAsync(cts.Token);
                await using var read = source.CreateCommand("SELECT nonce FROM health_probe WHERE id = 1");
                echoed = (string?)await read.ExecuteScalarAsync(cts.Token);
            }
            catch (Exception)
            {
                ok = false;
                databaseResult = Result(false, "nonce round trip failed");
            }
        }
        var body = new
        {
            app = "aspnet-docker",
            status = ok ? "ok" : "fail",
            checks = new { database = databaseResult, migrations = migrations.Result },
            nonce = echoed
        };
        return Results.Json(body, statusCode: ok ? 200 : 503);
    }
}
