using Microsoft.AspNetCore.Mvc;

namespace Salon.Booking;

[ApiController]
public class BookingController(
    AppointmentsService appointments,
    AppointmentSeriesService series,
    AvailabilityService availability,
    ScheduleService schedule) : ControllerBase
{
    [HttpGet("shops/{shopId}/availability")]
    public Task<List<DayAvailability>> GetAvailability(Guid shopId, [FromQuery] AvailabilityQuery query) =>
        availability.GetAvailability(shopId, query.ServiceId!.Value, query.Date!.Value, query.Days, query.StaffId);

    [HttpGet("shops/{shopId}/schedule")]
    public Task<ScheduleDay> GetSchedule(Guid shopId, [FromQuery] ScheduleQuery query) =>
        schedule.GetDay(shopId, query.Date!.Value);

    [HttpPost("appointments")]
    public async Task<IActionResult> Book(BookAppointmentRequest request) =>
        StatusCode(StatusCodes.Status201Created, await appointments.Book(request));

    [HttpPost("appointments/{id}/cancel")]
    public Task<AppointmentResponse> Cancel(Guid id) => appointments.Cancel(id);

    [HttpPost("appointment-series")]
    public async Task<IActionResult> BookSeries(BookSeriesRequest request) =>
        StatusCode(StatusCodes.Status201Created, await series.Book(request));

    [HttpPost("appointment-series/{id}/cancel")]
    public Task<SeriesResponse> CancelSeries(Guid id, CancelSeriesRequest request) => series.Cancel(id, request.From!.Value);
}
