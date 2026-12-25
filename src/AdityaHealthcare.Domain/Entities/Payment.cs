namespace AdityaHealthcare.Domain.Entities;

/// <summary>One payment per booking. The amount is copied from the service when the booking is made.</summary>
public class Payment
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; }

    /// <summary>Null until staff quote a price.</summary>
    public decimal? Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public string? GatewayOrderId { get; set; }
    public string? GatewayPaymentId { get; set; }
    public string? GatewayRefundId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
}
