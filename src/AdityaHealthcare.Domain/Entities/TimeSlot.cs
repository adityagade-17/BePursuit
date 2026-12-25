namespace AdityaHealthcare.Domain.Entities;

public class TimeSlot
{
    public int Id { get; set; }
    public int ServiceId { get; set; }
    public HealthService Service { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public int Capacity { get; set; }
    public int BookedCount { get; set; }
    public bool IsActive { get; set; } = true;
}
