# aspnet-docker

A bookings API built with ASP.NET Core minimal APIs and Npgsql on PostgreSQL. A booking has a guest name, a room, and check-in and check-out dates.

Migrations are SQL files embedded in the assembly and recorded in a `schema_migrations` table. Run the app with the single argument `migrate` to apply them. The web server never applies them itself.

## Endpoints

- `GET /health`: JSON report with `database` and `migrations` checks. Returns 200 when both pass, 503 otherwise. An optional `nonce` query parameter (1 to 64 characters from `A-Z a-z 0-9 _ -`) is written to the `health_probe` table, read back and returned.
- `GET /bookings`: all bookings.
- `GET /bookings/{id}`: one booking.
- `POST /bookings`: creates a booking from `{"guestName": "...", "room": "...", "checkIn": "2026-01-10", "checkOut": "2026-01-12"}`.

## Environment variables

- `DATABASE_URL`: PostgreSQL URL, `postgres://user:password@host:port/database`. When unset, the app connects to `localhost:5432`.
- `PORT`: HTTP port, 8080 by default.
