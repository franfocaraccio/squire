using Salon.Common;
using Salon.Shops;

namespace Salon.Booking;

public class AppointmentSeriesService(AppointmentRepository appointments, AvailabilityService availability, ShopsService shops)
{
    /// <summary>
    /// How many times to check and insert when a concurrent booking takes a slot between the check and the insert.
    /// The exclusion constraint makes the insert safe; retrying only matters when the clashing booking is cancelled again in between.
    /// </summary>
    private const int MaxAttempts = 3;

    /// <summary>Books every occurrence or none. Returns 409 with the start of each occurrence that is not available.</summary>
    public async Task<SeriesResponse> Book(BookSeriesRequest request)
    {
        var shop = await shops.GetShop(request.ShopId!.Value);
        var service = await shops.GetService(shop.Id, request.ServiceId!.Value);
        var staff = (await shops.GetStaffWithHours(shop.Id, request.StaffId!.Value))[0];
        var starts = OccurrenceStarts(request.Start!.Value.UtcDateTime, request.EveryWeeks!.Value, request.Count!.Value, shop.Timezone);

        for (var attempt = 1; ; attempt++)
        {
            var conflicts = await Conflicts(shop, staff, service, starts);
            if (conflicts.Count > 0)
            {
                throw new ConflictError("Some occurrences are not available", conflicts);
            }

            var seriesId = Guid.NewGuid();
            var series = new AppointmentSeries
            {
                Id = seriesId,
                ShopId = shop.Id,
                StaffId = staff.Id,
                ServiceId = service.Id,
                CustomerName = request.CustomerName!,
                CustomerPhone = request.CustomerPhone!,
                EveryWeeks = request.EveryWeeks!.Value,
                Count = request.Count!.Value,
                Appointments = starts.Select(start => new Appointment
                {
                    SeriesId = seriesId,
                    ShopId = shop.Id,
                    StaffId = staff.Id,
                    ServiceId = service.Id,
                    CustomerName = request.CustomerName!,
                    CustomerPhone = request.CustomerPhone!,
                    StartAt = start,
                    EndAt = start.AddMinutes(service.DurationMin),
                }).ToList(),
            };

            try
            {
                return SeriesResponse.From(await appointments.CreateSeries(series));
            }
            catch (OverlapException) when (attempt < MaxAttempts)
            {
                // A concurrent booking took a slot after the check. Nothing was saved; check again to report the conflicts.
            }
            catch (OverlapException)
            {
                var latest = await Conflicts(shop, staff, service, starts);
                throw new ConflictError("Some occurrences are not available", latest);
            }
        }
    }

    /// <summary>Cancels the booked occurrences on or after <paramref name="from"/> (shop time). Earlier occurrences do not change.</summary>
    public async Task<SeriesResponse> Cancel(Guid seriesId, DateOnly from)
    {
        var series = await appointments.FindSeriesById(seriesId) ?? throw new NotFoundError("Appointment series not found");
        var shop = await shops.GetShop(series.ShopId);
        await appointments.CancelSeriesFrom(series.Id, Time.WallClockToUtc(from, TimeOnly.MinValue, shop.Timezone));
        return SeriesResponse.From((await appointments.FindSeriesById(seriesId))!);
    }

    /// <summary>
    /// The UTC start of each occurrence. Each one is at the same wall-clock time as the first, in the shop's time zone,
    /// so the UTC time shifts by an hour when daylight saving time starts or ends between two occurrences.
    /// </summary>
    public static List<DateTime> OccurrenceStarts(DateTime firstStart, int everyWeeks, int count, string timezone)
    {
        var local = Time.ToLocal(firstStart, timezone);
        var date = DateOnly.FromDateTime(local);
        var time = TimeOnly.FromDateTime(local);
        return Enumerable.Range(0, count)
            .Select(i => i == 0 ? firstStart : Time.WallClockToUtc(date.AddDays(7 * everyWeeks * i), time, timezone))
            .ToList();
    }

    /// <summary>
    /// The ISO start of each occurrence the staff member cannot take: the same rules as a single booking.
    /// Loads only what overlaps the occurrences, in 2 queries for the whole series.
    /// </summary>
    private async Task<List<string>> Conflicts(Shop shop, Staff staff, Service service, List<DateTime> starts)
    {
        var windows = starts.Select(start => new Interval(start, start.AddMinutes(service.DurationMin))).ToList();
        var busy = (await availability.LoadBusy([staff.Id], windows)).For(staff.Id);
        var now = DateTime.UtcNow;
        return starts
            .Where(start => !AvailabilityService.IsFree(shop, staff, service, start, now, busy))
            .Select(Time.ToIso)
            .ToList();
    }
}
