using System.Globalization;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Application.Bookings;

public class BookingNotifier(IEmailSender email, IOptions<SiteOptions> site, IOptions<BookingOptions> options)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public Task ConfirmedAsync(BookingDto b, CancellationToken ct) =>
        SendAsync(b, $"Booking {b.Reference} is confirmed", "Your booking is confirmed.", ct);

    public Task MovedAsync(BookingDto b, CancellationToken ct) =>
        SendAsync(b, $"Booking {b.Reference} has a new time", "Your booking has been moved.", ct);

    public Task CancelledAsync(BookingDto b, CancellationToken ct) => SendAsync(b, $"Booking {b.Reference} is cancelled",
        b.PaymentStatus switch
        {
            PaymentStatus.Refunded => "Your booking is cancelled and your refund has been started.",
            PaymentStatus.RefundPending => "Your booking is cancelled. Our team will complete your refund.",
            _ => "Your booking is cancelled."
        }, ct);

    private Task SendAsync(BookingDto b, string subject, string opening, CancellationToken ct)
    {
        var start = TimeZoneInfo.ConvertTimeFromUtc(b.StartUtc, _zone);
        var when = start.ToString("dddd, d MMMM yyyy 'at' h:mm tt", CultureInfo.GetCultureInfo("en-IN"));
        return email.SendAsync(b.AccountEmail, subject,
            $"""
            {opening}

            Reference: {b.Reference}
            Service: {b.ServiceName}
            Time: {when}

            See your bookings: {site.Value.BaseUrl}/account

            {site.Value.Name}
            """, ct);
    }
}
