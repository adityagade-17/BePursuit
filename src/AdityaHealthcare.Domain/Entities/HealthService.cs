namespace AdityaHealthcare.Domain.Entities;

/// <summary>A service patients can book, such as a doctor visit at home.</summary>
public class HealthService
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public required string Summary { get; set; }
    public required string Description { get; set; }

    /// <summary>Bootstrap Icons name without the "bi-" prefix.</summary>
    public required string Icon { get; set; }

    /// <summary>Null means the price is quoted per request, so it cannot be paid online.</summary>
    public decimal? Price { get; set; }
    public int DurationMinutes { get; set; }
    public bool RequiresAddress { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }

    public ICollection<TimeSlot> TimeSlots { get; } = [];
    public ICollection<Practitioner> Practitioners { get; } = [];
}
