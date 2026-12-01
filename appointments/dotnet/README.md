# Salon Booking (.NET)

A booking service for barbershops and salons. Customers book online, and staff manage their day in a calendar.

## Requirements

- Docker with Docker Compose
- .NET SDK 10

## Run

```bash
cd appointments/dotnet
make setup            # restores the tools and packages and builds the solution
make seed             # starts PostgreSQL, applies the migrations, and loads the seed data
make dev              # starts the API and the UI on http://localhost:3000, and reloads on changes
make down             # stops PostgreSQL
```

Open http://localhost:3000 to book an appointment and see it in the day view.

## Stack

ASP.NET Core 10, Entity Framework Core 10 with Npgsql, and PostgreSQL 17.

## Structure

| Path | Contents |
|---|---|
| `src/Salon/Data/SalonDbContext.cs` | The data model. |
| `src/Salon/Migrations/` | EF Core migrations. Create one with `dotnet ef migrations add <Name> --project src/Salon`. `make seed` applies them. |
| `src/Salon/Shops/` | The shops module: shops, staff, working hours, time off, and services. |
| `src/Salon/Booking/` | The booking module: availability, booking, cancellation, and the schedule of one day. |
| `src/Salon/Common/Time.cs` | Time zone helpers. Working hours are local wall-clock times in the shop's time zone. |
| `src/Salon/wwwroot/index.html` | A booking page and a staff day view. It is plain HTML with no build step. |
| `tools/Seed/` | Applies the migrations and loads the seed data: Corner Barbers (3 staff) and Luxe Salon (30 staff, about 14,000 appointments). |

Each module has the same layers. A controller calls a service, and a service calls a repository.
Only repositories use the `DbContext`. A module reads another module's data only through that module's service.

`src/Salon/appsettings.json` holds the connection string and the port.

## API

| Method and path | Purpose |
|---|---|
| `GET /shops` | All shops, with their staff and services. |
| `GET /shops/{shopId}/availability?serviceId=&date=&days=&staffId=` | Free start times for `days` days from `date` (`YYYY-MM-DD`, shop time). Leave out `staffId` to include all staff. |
| `POST /appointments` | Books an appointment. Body: `shopId`, `serviceId`, `staffId` (optional), `start` (ISO 8601), `customerName`, `customerPhone`. Returns `201`, or `409` when the time is not available. |
| `POST /appointments/{id}/cancel` | Cancels an appointment. |
| `POST /appointment-series` | Books a series: the same service with the same staff member, every few weeks. Body: `shopId`, `serviceId`, `staffId`, `start` (ISO 8601, the first occurrence), `everyWeeks` (1 to 4), `count` (2 to 12), `customerName`, `customerPhone`. Every occurrence starts at the same local time in the shop's time zone, across daylight saving time changes. Books all occurrences or none: returns `201` with `id` and `occurrences`, or `409` with `conflicts` (the start of each occurrence that is not available). |
| `POST /appointment-series/{id}/cancel` | Body: `{ "from": "YYYY-MM-DD" }`. Cancels the occurrences on or after that date (shop time) and returns the series. |
| `GET /shops/{shopId}/schedule?date=` | The staff, working hours, time off, and appointments of one day. |

The server log shows the duration of each request.

## No double booking

Two booked appointments of the same staff member never overlap, even under concurrent requests. PostgreSQL enforces it with
the exclusion constraint `ex_appointments_staff_no_overlap` (GiST over `staff_id` and `tstzrange(start_at, end_at, '[)')`,
only for `status = 'booked'`, using the `btree_gist` extension). The services still check availability first, for a clear
`409` and the list of conflicts. When a concurrent booking wins the race, the insert fails with an exclusion violation or a
deadlock, nothing is saved, and the service checks again and answers `409`.

## Performance

Availability and booking checks load the busy intervals (booked appointments and time off) of all the staff members and
time windows they need in 2 queries, then compute in memory. The queries use range overlap
(`tstzrange(start_at, end_at, '[)') && <windows>`), which the GiST indexes answer without reading each staff member's
earlier history: the no-overlap constraint's index for appointments, and `ix_time_off_staff_id_period` for time off.
