namespace Salon.Booking;

/// <summary>A recurring booking: the same service with the same staff member, every few weeks. Each occurrence is a normal appointment.</summary>
public class AppointmentSeries
{
    public Guid Id { get; set; }
    public Guid ShopId { get; set; }
    public Guid StaffId { get; set; }
    public Guid ServiceId { get; set; }
    public required string CustomerName { get; set; }
    public required string CustomerPhone { get; set; }
    public int EveryWeeks { get; set; }
    public int Count { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Appointment> Appointments { get; set; } = [];
}
