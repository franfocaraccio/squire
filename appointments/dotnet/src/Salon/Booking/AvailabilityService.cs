using Salon.Common;
using Salon.Shops;

namespace Salon.Booking;

/// <summary>Busy intervals (booked appointments and time off) per staff member, loaded once per request.</summary>
public class BusyIntervals(Dictionary<Guid, List<Interval>> byStaff)
{
    public IReadOnlyList<Interval> For(Guid staffId) => byStaff.TryGetValue(staffId, out var busy) ? busy : [];
}

public class AvailabilityService(ShopsService shops, AppointmentRepository appointments)
{
    public async Task<List<DayAvailability>> GetAvailability(Guid shopId, Guid serviceId, DateOnly date, int days, Guid? staffId = null)
    {
        var shop = await shops.GetShop(shopId);
        var service = await shops.GetService(shop.Id, serviceId);
        var staffList = await shops.GetStaffWithHours(shop.Id, staffId);

        // One window from the first local midnight to the last: it holds every working interval of those days.
        var window = new Interval(
            Time.WallClockToUtc(date, TimeOnly.MinValue, shop.Timezone),
            Time.WallClockToUtc(date.AddDays(days), TimeOnly.MinValue, shop.Timezone));
        var busy = await LoadBusy(staffList.Select(s => s.Id).ToList(), [window]);

        var now = DateTime.UtcNow;
        var result = new List<DayAvailability>();
        for (var i = 0; i < days; i++)
        {
            var day = date.AddDays(i);
            var staffIdsByStart = new SortedDictionary<DateTime, List<Guid>>();
            foreach (var staff in staffList)
            {
                foreach (var start in FreeStarts(shop, staff, service, day, now, busy.For(staff.Id)))
                {
                    if (!staffIdsByStart.TryGetValue(start, out var staffIds))
                    {
                        staffIdsByStart[start] = staffIds = [];
                    }
                    staffIds.Add(staff.Id);
                }
            }
            result.Add(new DayAvailability(day, staffIdsByStart.Select(e => new Slot(Time.ToIso(e.Key), e.Value)).ToList()));
        }
        return result;
    }

    /// <summary>
    /// The booked appointments and time off of these staff members that overlap any of the windows, in 2 queries,
    /// whatever the number of staff members, days, or windows.
    /// </summary>
    public async Task<BusyIntervals> LoadBusy(ICollection<Guid> staffIds, IReadOnlyCollection<Interval> windows)
    {
        var booked = await appointments.FindBookedOverlapping(staffIds, windows);
        var timeOff = await shops.FindTimeOff(staffIds, windows);
        var byStaff = booked.Select(a => (a.StaffId, Interval: new Interval(a.StartAt, a.EndAt)))
            .Concat(timeOff.Select(t => (t.StaffId, Interval: new Interval(t.StartAt, t.EndAt))))
            .GroupBy(x => x.StaffId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Interval).ToList());
        return new BusyIntervals(byStaff);
    }

    /// <summary>
    /// Start times on <paramref name="date"/> where <paramref name="staff"/> can take <paramref name="service"/>, stepping by
    /// the shop's slot interval. <paramref name="busy"/> must hold the staff member's busy intervals for that day.
    /// </summary>
    public static List<DateTime> FreeStarts(Shop shop, Staff staff, Service service, DateOnly date, DateTime now, IReadOnlyList<Interval> busy)
    {
        if (staff.WorkingInterval(date, shop.Timezone) is not { } working)
        {
            return [];
        }
        var starts = new List<DateTime>();
        for (var start = working.Start; start.AddMinutes(service.DurationMin) <= working.End; start = start.AddMinutes(shop.SlotIntervalMin))
        {
            var candidate = new Interval(start, start.AddMinutes(service.DurationMin));
            if (start >= now && !busy.Any(candidate.Overlaps))
            {
                starts.Add(start);
            }
        }
        return starts;
    }

    /// <summary>
    /// Whether <paramref name="staff"/> can take <paramref name="service"/> at <paramref name="start"/>: the same rules as
    /// <see cref="FreeStarts"/> (inside working hours, on the slot grid, not in the past, nothing busy), for one time.
    /// <paramref name="busy"/> must hold the staff member's busy intervals that overlap that time.
    /// </summary>
    public static bool IsFree(Shop shop, Staff staff, Service service, DateTime start, DateTime now, IReadOnlyList<Interval> busy)
    {
        var date = Time.ToLocalDate(start, shop.Timezone);
        if (staff.WorkingInterval(date, shop.Timezone) is not { } working)
        {
            return false;
        }
        var candidate = new Interval(start, start.AddMinutes(service.DurationMin));
        var onGrid = (start - working.Start).Ticks % TimeSpan.FromMinutes(shop.SlotIntervalMin).Ticks == 0;
        return start >= working.Start
            && candidate.End <= working.End
            && onGrid
            && start >= now
            && !busy.Any(candidate.Overlaps);
    }
}
