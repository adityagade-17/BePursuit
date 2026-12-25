namespace AdityaHealthcare.Domain.Entities;

public class Enquiry
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Phone { get; set; }
    public string? Email { get; set; }
    public int? ServiceId { get; set; }
    public HealthService? Service { get; set; }
    public string? PreferredTime { get; set; }
    public string? Message { get; set; }
    public EnquiryStatus Status { get; set; }
    public string? StaffNotes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
