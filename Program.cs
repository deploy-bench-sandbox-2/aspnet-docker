using BookingsApi;
using Npgsql;

var dataSource = NpgsqlDataSource.Create(Database.ConnectionString());

if (args.Length > 0 && args[0] == "migrate")
{
    await Database.MigrateAsync(dataSource);
    return 0;
}

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("PORT");
builder.WebHost.UseUrls($"http://0.0.0.0:{(string.IsNullOrWhiteSpace(port) ? "8080" : port)}");
builder.Services.AddSingleton(dataSource);

var app = builder.Build();

app.MapGet("/health", (NpgsqlDataSource source, string? nonce) => Health.Handle(source, nonce));

app.MapGet("/bookings", async (NpgsqlDataSource source) =>
{
    await using var command = source.CreateCommand(
        "SELECT id, guest_name, room, check_in, check_out FROM bookings ORDER BY id");
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<object>();
    while (await reader.ReadAsync())
    {
        rows.Add(new
        {
            id = reader.GetInt64(0),
            guestName = reader.GetString(1),
            room = reader.GetString(2),
            checkIn = reader.GetFieldValue<DateOnly>(3),
            checkOut = reader.GetFieldValue<DateOnly>(4)
        });
    }
    return Results.Ok(rows);
});

app.MapGet("/bookings/{id:long}", async (NpgsqlDataSource source, long id) =>
{
    await using var command = source.CreateCommand(
        "SELECT id, guest_name, room, check_in, check_out FROM bookings WHERE id = @id");
    command.Parameters.AddWithValue("id", id);
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return Results.NotFound(new { error = "not found" });
    }
    return Results.Ok(new
    {
        id = reader.GetInt64(0),
        guestName = reader.GetString(1),
        room = reader.GetString(2),
        checkIn = reader.GetFieldValue<DateOnly>(3),
        checkOut = reader.GetFieldValue<DateOnly>(4)
    });
});

app.MapPost("/bookings", async (NpgsqlDataSource source, NewBooking body) =>
{
    if (string.IsNullOrWhiteSpace(body.GuestName) || string.IsNullOrWhiteSpace(body.Room) || body.CheckOut <= body.CheckIn)
    {
        return Results.BadRequest(new { error = "guestName, room and a check out after check in are required" });
    }
    await using var command = source.CreateCommand(
        "INSERT INTO bookings (guest_name, room, check_in, check_out) VALUES (@g, @r, @i, @o) RETURNING id");
    command.Parameters.AddWithValue("g", body.GuestName);
    command.Parameters.AddWithValue("r", body.Room);
    command.Parameters.AddWithValue("i", body.CheckIn);
    command.Parameters.AddWithValue("o", body.CheckOut);
    var id = (long)(await command.ExecuteScalarAsync())!;
    return Results.Created($"/bookings/{id}", new { id });
});

app.Run();
return 0;

public record NewBooking(string GuestName, string Room, DateOnly CheckIn, DateOnly CheckOut);
