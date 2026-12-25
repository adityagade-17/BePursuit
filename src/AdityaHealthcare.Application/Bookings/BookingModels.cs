using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;

namespace AdityaHealthcare.Application.Bookings;

public class CreateBookingRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a time.")] public int TimeSlotId { get; set; }
    [Required, StringLength(100, MinimumLength = 2)] public string PatientName { get; set; } = "";
    [Required, RegularExpression(Patterns.Phone, ErrorMessage = Patterns.PhoneMessage)] public string ContactPhone { get; set; } = "";
    [StringLength(300)] public string? Address { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
}

public class RescheduleRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a time.")] public int TimeSlotId { get; set; }
}

public class CancelBookingRequest
{
    [StringLength(300)] public string? Reason { get; set; }
}

public class SetBookingStatusRequest
{
    public BookingStatus Status { get; set; }
    [StringLength(300)] public string? Reason { get; set; }
}

public class AssignPractitionerRequest
{
    public int? PractitionerId { get; set; }
}

public class SetAmountRequest
{
    [Range(1, 1_000_000)] public decimal Amount { get; set; }
}

public class BookingQuery : PageQuery
{
    public BookingStatus? Status { get; set; }
    public PaymentStatus? PaymentStatus { get; set; }
    public int? ServiceId { get; set; }
}

public record BookingDto(
    int Id, string Reference, int ServiceId, string ServiceName, DateTime StartUtc, int DurationMinutes,
    string PatientName, string ContactPhone, string? Address, string? Notes,
    BookingStatus Status, string? CancellationReason, DateTime CreatedAtUtc,
    decimal? Amount, PaymentMethod PaymentMethod, PaymentStatus PaymentStatus,
    int? PractitionerId, string? PractitionerName, string AccountEmail)
{
    /// <summary>Whether the patient can still cancel or move this booking. Set by the service.</summary>
    public bool CanChange { get; init; }

    public static readonly Expression<Func<Booking, BookingDto>> Projection = b => new BookingDto(
        b.Id, b.Reference, b.ServiceId, b.Service.Name, b.TimeSlot.StartUtc, b.Service.DurationMinutes,
        b.PatientName, b.ContactPhone, b.Address, b.Notes,
        b.Status, b.CancellationReason, b.CreatedAtUtc,
        b.Payment.Amount, b.Payment.Method, b.Payment.Status,
        b.PractitionerId, b.Practitioner == null ? null : b.Practitioner.FullName, b.User.Email);
}
