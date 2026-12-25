using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AdityaHealthcare.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<HealthService> Services => Set<HealthService>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Practitioner> Practitioners => Set<Practitioner>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Enquiry> Enquiries => Set<Enquiry>();

    public Task InTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        var firstTry = true;
        return Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            if (!firstTry) ChangeTracker.Clear();
            firstTry = false;
            await using var transaction = await Database.BeginTransactionAsync(token);
            await work(token);
            await transaction.CommitAsync(token);
        }, ct);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcConverter>();
        configuration.Properties<decimal>().HavePrecision(10, 2);
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    /// <summary>SQL Server does not store the time zone, so mark every value read back as UTC.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
