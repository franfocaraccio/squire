using Salon.Common;
using Salon.Shops;

namespace Salon.Booking;

public class AppointmentsService(AppointmentRepository appointments, AvailabilityService availability, ShopsService shops)
{
    /// <summary>When a concurrent booking clashes with the insert, how many times to check (and, with no staff member requested, pick) again.</summary>
    private const int MaxAttempts = 3;

    public async Task<AppointmentResponse> Book(BookAppointmentRequest request)
    {
        var shop = await shops.GetShop(request.ShopId!.Value);
        var service = await shops.GetService(shop.Id, request.ServiceId!.Value);
        // The requested staff member, or every staff member of the shop (by name) when none is requested.
        var candidates = await shops.GetStaffWithHours(shop.Id, request.StaffId);
        var start = request.Start!.Value.UtcDateTime;
        var window = new Interval(start, start.AddMinutes(service.DurationMin));

        for (var attempt = 1; ; attempt++)
        {
            // Only what overlaps the requested time, for all candidates at once: 2 queries.
            var busy = await availability.LoadBusy(candidates.Select(s => s.Id).ToList(), [window]);
            var now = DateTime.UtcNow;
            var staff = candidates.FirstOrDefault(s => AvailabilityService.IsFree(shop, s, service, start, now, busy.For(s.Id)))
                ?? throw new ConflictError("This time is not available");

            try
            {
                var appointment = await appointments.Create(new Appointment
                {
                    ShopId = shop.Id,
                    StaffId = staff.Id,
                    ServiceId = service.Id,
                    CustomerName = request.CustomerName!,
                    CustomerPhone = request.CustomerPhone!,
                    StartAt = window.Start,
                    EndAt = window.End,
                });
                return AppointmentResponse.From(appointment);
            }
            catch (OverlapException) when (attempt < MaxAttempts)
            {
                // A concurrent booking clashed after the check. Check again: it reports 409 once that booking is committed,
                // and with no staff member requested it picks another free one.
            }
            catch (OverlapException)
            {
                throw new ConflictError("This time is not available");
            }
        }
    }

    public async Task<AppointmentResponse> Cancel(Guid id)
    {
        var appointment = await appointments.FindById(id) ?? throw new NotFoundError("Appointment not found");
        if (appointment.Status == AppointmentStatus.Cancelled)
        {
            return AppointmentResponse.From(appointment);
        }
        return AppointmentResponse.From(await appointments.UpdateStatus(id, AppointmentStatus.Cancelled));
    }
}
