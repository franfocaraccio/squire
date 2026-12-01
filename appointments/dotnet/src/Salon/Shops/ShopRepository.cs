using Microsoft.EntityFrameworkCore;
using Salon.Common;
using Salon.Data;

namespace Salon.Shops;

public class ShopRepository(SalonDbContext db)
{
    public Task<List<ShopWithCatalog>> FindAllWithCatalog() =>
        db.Shops
            .OrderBy(s => s.Name)
            .Select(s => new ShopWithCatalog(
                s.Id,
                s.Name,
                s.Timezone,
                s.SlotIntervalMin,
                s.Staff.OrderBy(st => st.Name).Select(st => new StaffSummary(st.Id, st.Name)).ToList(),
                s.Services.OrderBy(sv => sv.Name).Select(sv => new ServiceSummary(sv.Id, sv.Name, sv.DurationMin, sv.PriceCents)).ToList()))
            .ToListAsync();

    public Task<Shop?> FindShop(Guid shopId) =>
        db.Shops.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shopId);

    public Task<Service?> FindService(Guid shopId, Guid serviceId) =>
        db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId && s.ShopId == shopId);

    /// <summary>All staff of the shop, or only <paramref name="staffId"/> when it is given.</summary>
    public Task<List<Staff>> FindStaffWithHours(Guid shopId, Guid? staffId) =>
        db.Staff
            .AsNoTracking()
            .Include(s => s.WorkingHours)
            .Where(s => s.ShopId == shopId && (staffId == null || s.Id == staffId))
            .OrderBy(s => s.Name)
            .ToListAsync();

    /// <summary>Time off of these staff members that overlaps any of the windows. Uses the GiST index ix_time_off_staff_id_period.</summary>
    public Task<List<TimeOff>> FindTimeOff(ICollection<Guid> staffIds, IReadOnlyCollection<Interval> windows) =>
        db.TimeOff
            .FromSql($"""
                SELECT * FROM time_off
                WHERE staff_id = ANY({staffIds.ToArray()})
                  AND tstzrange(start_at, end_at, '[)') && {TimeWindows.ToMultirangeParameter(windows)}
                """)
            .AsNoTracking()
            .OrderBy(t => t.StartAt)
            .ToListAsync();
}
