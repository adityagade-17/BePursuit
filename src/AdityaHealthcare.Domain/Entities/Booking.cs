namespace AdityaHealthcare.Domain.Entities;

public class Booking
{
    public int Id { get; set; }
    public required string Reference { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int ServiceId { get; set; }
    public HealthService Service { get; set; } = null!;
    public int TimeSlotId { get; set; }
    public TimeSlot TimeSlot { get; set; } = null!;
    public int? PractitionerId { get; set; }
    public Practitioner? Practitioner { get; set; }

    public required string PatientName { get; set; }
    public required string ContactPhone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }

    public BookingStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancellationReason { get; set; }

    public Payment Payment { get; set; } = null!;
}
