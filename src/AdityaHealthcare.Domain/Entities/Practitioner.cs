namespace AdityaHealthcare.Domain.Entities;

/// <summary>A doctor, nurse, technician or therapist who carries out visits.</summary>
public class Practitioner
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Specialty { get; set; }
    public string? Qualification { get; set; }
    public string? RegistrationNumber { get; set; }
    public required string Phone { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<HealthService> Services { get; } = [];
    public ICollection<Booking> Bookings { get; } = [];
}
