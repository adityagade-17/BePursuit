using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AdityaHealthcare.Application.Common;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<HealthService> Services { get; }
    DbSet<TimeSlot> TimeSlots { get; }
    DbSet<Practitioner> Practitioners { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Enquiry> Enquiries { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Runs the work in one transaction. It may run again after a transient database error.</summary>
    Task InTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct);
}

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(User user);
    TimeSpan RefreshTokenLifetime { get; }
}

public interface IEmailSender
{
    /// <summary>Sends an email. Failures are logged and never thrown, so they cannot undo the caller's work.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public interface IPaymentGateway
{
    bool IsEnabled { get; }
    string PublicKey { get; }
    Task<string> CreateOrderAsync(decimal amount, string currency, string receipt, CancellationToken ct);
    bool IsPaymentSignatureValid(string orderId, string paymentId, string signature);
    bool IsWebhookSignatureValid(string rawBody, string signature);
    Task<string> RefundAsync(string paymentId, decimal amount, string idempotencyKey, CancellationToken ct);
}
