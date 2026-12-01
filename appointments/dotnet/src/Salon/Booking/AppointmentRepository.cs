using Microsoft.EntityFrameworkCore;
using Npgsql;
using Salon.Common;
using Salon.Data;

namespace Salon.Booking;

/// <summary>Thrown when an insert would make two booked appointments of one staff member overlap.</summary>
public class OverlapException(Exception inner) : Exception("A booked appointment of this staff member overlaps", inner);

public class AppointmentRepository(SalonDbContext db)
{
    /// <exception cref="OverlapException">Another booked appointment of the staff member overlaps.</exception>
    public async Task<Appointment> Create(Appointment appointment)
    {
        db.Appointments.Add(appointment);
        await SaveChangesGuardingOverlap();
        return appointment;
    }

    /// <summary>Inserts the series and all its appointments in one transaction: all of them or none.</summary>
    /// <exception cref="OverlapException">An occurrence overlaps another booked appointment of the staff member.</exception>
    public async Task<AppointmentSeries> CreateSeries(AppointmentSeries series)
    {
        db.AppointmentSeries.Add(series);
        await SaveChangesGuardingOverlap();
        return series;
    }

    public Task<Appointment?> FindById(Guid id) =>
        db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);

    public Task<AppointmentSeries?> FindSeriesById(Guid id) =>
        db.AppointmentSeries
            .AsNoTracking()
            .Include(s => s.Appointments.OrderBy(a => a.StartAt))
            .FirstOrDefaultAsync(s => s.Id == id);

    public async Task<Appointment> UpdateStatus(Guid id, AppointmentStatus status)
    {
        var appointment = await db.Appointments.FirstAsync(a => a.Id == id);
        appointment.Status = status;
        appointment.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return appointment;
    }

    /// <summary>Cancels the booked appointments of a series that start at or after <paramref name="from"/>, in one statement.</summary>
    public Task<int> CancelSeriesFrom(Guid seriesId, DateTime from) =>
        db.Appointments
            .Where(a => a.SeriesId == seriesId && a.Status == AppointmentStatus.Booked && a.StartAt >= from)
            .ExecuteUpdateAsync(set => set
                .SetProperty(a => a.Status, AppointmentStatus.Cancelled)
                .SetProperty(a => a.UpdatedAt, DateTime.UtcNow));

    /// <summary>
    /// Booked appointments of these staff members that overlap any of the windows. The condition matches the no-overlap
    /// exclusion constraint (including its status = 'booked' predicate), so PostgreSQL answers it from that GiST index.
    /// </summary>
    public Task<List<Appointment>> FindBookedOverlapping(ICollection<Guid> staffIds, IReadOnlyCollection<Interval> windows) =>
        db.Appointments
            .FromSql($"""
                SELECT * FROM appointments
                WHERE staff_id = ANY({staffIds.ToArray()})
                  AND status = 'booked'
                  AND tstzrange(start_at, end_at, '[)') && {TimeWindows.ToMultirangeParameter(windows)}
                """)
            .AsNoTracking()
            .ToListAsync();

    /// <summary>Appointments in any status that overlap [from, to), with the service.</summary>
    public Task<List<Appointment>> FindWithServiceOverlapping(ICollection<Guid> staffIds, DateTime from, DateTime to) =>
        db.Appointments
            .AsNoTracking()
            .Include(a => a.Service)
            .Where(a => staffIds.Contains(a.StaffId) && a.StartAt < to && a.EndAt > from)
            .OrderBy(a => a.StartAt)
            .ToListAsync();

    /// <summary>
    /// Saves, turning a clash with another booking into <see cref="OverlapException"/>. The database rolls the whole
    /// SaveChanges back, and the failed entities are detached so the context stays usable.
    /// </summary>
    /// <remarks>
    /// Two clashes are possible:
    /// a violation of the no-overlap exclusion constraint (another booking already committed), and a deadlock.
    /// EF Core orders the inserts of one SaveChanges by key, not by time, so two concurrent series that overlap can each
    /// wait on a row the other inserted. PostgreSQL aborts one of them. The only waits on appointments come from the
    /// exclusion constraint, so a deadlock here also means another booking overlaps; the caller checks again.
    /// </remarks>
    private async Task SaveChangesGuardingOverlap()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception e) when (IsOverlap(e))
        {
            db.ChangeTracker.Clear();
            throw new OverlapException(e);
        }
    }

    private static bool IsOverlap(Exception e)
    {
        // Npgsql's execution strategy wraps transient errors (such as a deadlock) in an InvalidOperationException.
        for (var inner = e; inner is not null; inner = inner.InnerException)
        {
            if (inner is PostgresException postgres)
            {
                return postgres is { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: SalonDbContext.NoOverlapConstraint }
                    or { SqlState: PostgresErrorCodes.DeadlockDetected };
            }
        }
        return false;
    }
}
