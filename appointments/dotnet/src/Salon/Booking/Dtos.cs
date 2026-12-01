using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Salon.Common;

namespace Salon.Booking;

public class AvailabilityQuery
{
    [Required]
    public Guid? ServiceId { get; init; }

    /// <summary>First local date in the shop's time zone.</summary>
    [Required]
    public DateOnly? Date { get; init; }

    [Range(1, 31)]
    public int Days { get; init; } = 7;

    /// <summary>Leave out to include all staff of the shop.</summary>
    public Guid? StaffId { get; init; }
}

public class ScheduleQuery
{
    [Required]
    public DateOnly? Date { get; init; }
}

public class BookAppointmentRequest
{
    [Required]
    public Guid? ShopId { get; init; }

    [Required]
    public Guid? ServiceId { get; init; }

    /// <summary>Leave out to book any available staff member.</summary>
    public Guid? StaffId { get; init; }

    /// <summary>ISO 8601 instant, for example 2026-12-01T15:00:00.000Z</summary>
    [Required]
    public DateTimeOffset? Start { get; init; }

    [Required]
    public string? CustomerName { get; init; }

    [Required]
    public string? CustomerPhone { get; init; }
}

public class BookSeriesRequest
{
    [Required]
    public Guid? ShopId { get; init; }

    [Required]
    public Guid? ServiceId { get; init; }

    [Required]
    public Guid? StaffId { get; init; }

    /// <summary>ISO 8601 instant of the first occurrence. Every occurrence starts at the same local time in the shop's time zone.</summary>
    [Required]
    public DateTimeOffset? Start { get; init; }

    [Required, Range(1, 4)]
    public int? EveryWeeks { get; init; }

    [Required, Range(2, 12)]
    public int? Count { get; init; }

    [Required]
    public string? CustomerName { get; init; }

    [Required]
    public string? CustomerPhone { get; init; }
}

public class CancelSeriesRequest
{
    /// <summary>Local date in the shop's time zone. Occurrences on or after it are cancelled.</summary>
    [Required]
    public DateOnly? From { get; init; }
}

public record SeriesResponse
{
    public Guid Id { get; init; }
    public Guid ShopId { get; init; }
    public Guid StaffId { get; init; }
    public Guid ServiceId { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerPhone { get; init; }
    public int EveryWeeks { get; init; }
    public int Count { get; init; }
    /// <summary>One appointment per occurrence, in time order, in any status.</summary>
    public required List<AppointmentResponse> Occurrences { get; init; }

    public static SeriesResponse From(AppointmentSeries series) => new()
    {
        Id = series.Id,
        ShopId = series.ShopId,
        StaffId = series.StaffId,
        ServiceId = series.ServiceId,
        CustomerName = series.CustomerName,
        CustomerPhone = series.CustomerPhone,
        EveryWeeks = series.EveryWeeks,
        Count = series.Count,
        Occurrences = series.Appointments.OrderBy(a => a.StartAt).Select(AppointmentResponse.From).ToList(),
    };
}

public record AppointmentResponse
{
    public Guid Id { get; init; }
    public Guid ShopId { get; init; }
    public Guid StaffId { get; init; }
    public Guid ServiceId { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerPhone { get; init; }
    public required string Start { get; init; }
    public required string End { get; init; }
    public required string Status { get; init; }

    public static AppointmentResponse From(Appointment appointment) => new()
    {
        Id = appointment.Id,
        ShopId = appointment.ShopId,
        StaffId = appointment.StaffId,
        ServiceId = appointment.ServiceId,
        CustomerName = appointment.CustomerName,
        CustomerPhone = appointment.CustomerPhone,
        Start = Time.ToIso(appointment.StartAt),
        End = Time.ToIso(appointment.EndAt),
        Status = appointment.Status.ToString().ToLowerInvariant(),
    };
}

public record Slot(string Start, List<Guid> StaffIds);

public record DayAvailability(DateOnly Date, List<Slot> Slots);

public record ScheduleInterval(string Start, string End);

public record ScheduleTimeOff(string Start, string End, string? Reason);

public record ScheduledAppointment : AppointmentResponse
{
    [SetsRequiredMembers]
    public ScheduledAppointment(AppointmentResponse appointment, string serviceName) : base(appointment) => ServiceName = serviceName;

    public string ServiceName { get; }
}

public record StaffSchedule(
    Guid Id,
    string Name,
    ScheduleInterval? WorkingHours,
    List<ScheduleTimeOff> TimeOff,
    List<ScheduledAppointment> Appointments);

public record ScheduleDay(DateOnly Date, string Timezone, List<StaffSchedule> Staff);
