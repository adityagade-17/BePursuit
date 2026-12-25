using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using AdityaHealthcare.Application.Bookings;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AdityaHealthcare.Application.Payments;

public class CreateOrderRequest
{
    [Range(1, int.MaxValue)] public int BookingId { get; set; }
}

/// <summary>Everything the browser needs to open the payment window.</summary>
public record CheckoutDto(string Key, string OrderId, long AmountInPaise, string Currency, string Reference, string Name, string Email, string Phone);

public class VerifyPaymentRequest
{
    [Required, StringLength(64)] public string OrderId { get; set; } = "";
    [Required, StringLength(64)] public string PaymentId { get; set; } = "";
    [Required, StringLength(256)] public string Signature { get; set; } = "";
}

public class PaymentService(
    IAppDbContext db, IPaymentGateway gateway, BookingNotifier notifier, TimeProvider clock, ILogger<PaymentService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<CheckoutDto> CreateOrderAsync(int userId, CreateOrderRequest request, CancellationToken ct)
    {
        if (!gateway.IsEnabled) throw new InvalidRequestException("Online payment is not available right now.");

        var payment = await db.Payments.Include(p => p.Booking).ThenInclude(b => b.User)
            .SingleOrDefaultAsync(p => p.BookingId == request.BookingId && p.Booking.UserId == userId, ct)
            ?? throw new NotFoundException("The booking");
        var booking = payment.Booking;

        if (payment.Status != PaymentStatus.Due || booking.Status is BookingStatus.Cancelled or BookingStatus.NoShow)
            throw new ConflictException("There is nothing to pay for this booking.");
        if (payment.Amount is not { } amount)
            throw new ConflictException("The price of this booking has not been confirmed yet.");

        // An order accepts several attempts, so it is reused if the first payment fails.
        if (payment.GatewayOrderId is null)
        {
            payment.GatewayOrderId = await gateway.CreateOrderAsync(amount, payment.Currency, booking.Reference, ct);
            await db.SaveChangesAsync(ct);
        }

        return new CheckoutDto(gateway.PublicKey, payment.GatewayOrderId, (long)(amount * 100), payment.Currency,
            booking.Reference, booking.User.FullName, booking.User.Email, booking.ContactPhone);
    }

    /// <summary>Called by the browser after payment. The signature proves the result came from the gateway.</summary>
    public async Task<BookingDto> VerifyAsync(int userId, VerifyPaymentRequest request, CancellationToken ct)
    {
        if (!gateway.IsPaymentSignatureValid(request.OrderId, request.PaymentId, request.Signature))
            throw new InvalidRequestException("This payment could not be verified. If money was taken, please contact us.");

        var bookingId = await db.Payments
            .Where(p => p.GatewayOrderId == request.OrderId && p.Booking.UserId == userId)
            .Select(p => (int?)p.BookingId).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("The payment");
        await RecordPaidAsync(request.OrderId, request.PaymentId, ct);
        return await ReadBookingAsync(bookingId, ct);
    }

    /// <summary>Called by the gateway itself, so a payment counts even if the patient closed the browser.</summary>
    public async Task HandleWebhookAsync(string rawBody, string signature, CancellationToken ct)
    {
        if (!gateway.IsWebhookSignatureValid(rawBody, signature)) throw new InvalidRequestException("Invalid signature.");

        using var json = JsonDocument.Parse(rawBody);
        var root = json.RootElement;
        if (root.GetProperty("event").GetString() is not ("payment.captured" or "order.paid")) return;

        var entity = root.GetProperty("payload").GetProperty("payment").GetProperty("entity");
        var orderId = entity.GetProperty("order_id").GetString();
        var paymentId = entity.GetProperty("id").GetString();
        if (orderId is not null && paymentId is not null) await RecordPaidAsync(orderId, paymentId, ct);
    }

    public async Task<BookingDto> MarkReceivedAsync(int bookingId, CancellationToken ct)
    {
        var now = Now;
        var rows = await db.Payments
            .Where(p => p.BookingId == bookingId && p.Status == PaymentStatus.Due && p.Method == PaymentMethod.AtVisit
                        && p.Amount != null && p.Booking.Status != BookingStatus.Cancelled)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Paid).SetProperty(p => p.PaidAtUtc, now), ct);
        var booking = await ReadBookingAsync(bookingId, ct);
        return rows > 0 ? booking : throw new ConflictException("Set the amount first, and check the payment is still due at the visit.");
    }

    public async Task<BookingDto> SetAmountAsync(int bookingId, SetAmountRequest request, CancellationToken ct)
    {
        var rows = await db.Payments
            .Where(p => p.BookingId == bookingId && p.Status == PaymentStatus.Due && p.GatewayOrderId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Amount, request.Amount), ct);
        var booking = await ReadBookingAsync(bookingId, ct);
        return rows > 0 ? booking : throw new ConflictException("The amount can only change before payment starts.");
    }

    /// <summary>Staff use this to retry a refund the gateway rejected, or to record cash they handed back.</summary>
    public async Task<BookingDto> RetryRefundAsync(int bookingId, CancellationToken ct)
    {
        if (!await TryRefundAsync(bookingId, ct, cashReturned: true))
            throw new GatewayException("The refund did not go through. Please check the payment gateway dashboard.");
        return await ReadBookingAsync(bookingId, ct);
    }

    /// <param name="cashReturned">True only when staff confirm they gave cash back. Cash is never marked refunded by itself.</param>
    public async Task<bool> TryRefundAsync(int bookingId, CancellationToken ct, bool cashReturned = false)
    {
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.BookingId == bookingId, ct)
                      ?? throw new NotFoundException("The booking");
        if (payment.Status != PaymentStatus.RefundPending) return payment.Status == PaymentStatus.Refunded;

        string? refundId = null;
        if (payment.GatewayPaymentId is { } gatewayPaymentId)
        {
            try
            {
                refundId = await gateway.RefundAsync(gatewayPaymentId, payment.Amount!.Value, $"refund-{payment.Id}-{payment.CreatedAtUtc.Ticks}", ct);
            }
            catch (GatewayException ex)
            {
                logger.LogError(ex, "Refund failed for booking {BookingId}. Staff must retry it.", bookingId);
                return false;
            }
        }
        else if (!cashReturned)
        {
            return false;
        }

        var now = Now;
        await db.Payments.Where(p => p.Id == payment.Id && p.Status == PaymentStatus.RefundPending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, PaymentStatus.Refunded)
                .SetProperty(p => p.GatewayRefundId, refundId)
                .SetProperty(p => p.RefundedAtUtc, now), ct);
        return true;
    }

    private async Task RecordPaidAsync(string orderId, string paymentId, CancellationToken ct)
    {
        var bookingId = 0;
        var newlyConfirmed = false;
        var refundNeeded = false;
        await db.InTransactionAsync(async token =>
        {
            newlyConfirmed = refundNeeded = false;
            var now = Now;
            bookingId = await db.Payments.Where(p => p.GatewayOrderId == orderId).Select(p => p.BookingId).SingleOrDefaultAsync(token);
            if (bookingId == 0) return;

            // Cancelled is included: money can arrive just after the slot was given back.
            var rows = await db.Payments
                .Where(p => p.BookingId == bookingId && (p.Status == PaymentStatus.Due || p.Status == PaymentStatus.Cancelled))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Method, PaymentMethod.Online)
                    .SetProperty(p => p.GatewayPaymentId, paymentId)
                    .SetProperty(p => p.PaidAtUtc, now), token);
            if (rows == 0) return;

            newlyConfirmed = await db.Bookings.Where(b => b.Id == bookingId && b.Status == BookingStatus.PendingPayment)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Confirmed), token) > 0;
            refundNeeded = await db.Payments.Where(p => p.BookingId == bookingId && p.Booking.Status == BookingStatus.Cancelled)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.RefundPending), token) > 0;
        }, ct);

        if (bookingId == 0)
        {
            logger.LogWarning("Received a payment for unknown order {OrderId}.", orderId);
            return;
        }
        if (newlyConfirmed) await notifier.ConfirmedAsync(await ReadBookingAsync(bookingId, ct), ct);
        if (refundNeeded) await TryRefundAsync(bookingId, ct);
    }

    private async Task<BookingDto> ReadBookingAsync(int id, CancellationToken ct) =>
        await db.Bookings.AsNoTracking().Where(b => b.Id == id).Select(BookingDto.Projection).SingleOrDefaultAsync(ct)
        ?? throw new NotFoundException("The booking");
}
