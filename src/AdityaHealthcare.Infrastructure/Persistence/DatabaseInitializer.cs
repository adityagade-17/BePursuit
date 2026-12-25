using AdityaHealthcare.Application.Auth;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Application.Slots;
using AdityaHealthcare.Domain;
using AdityaHealthcare.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Infrastructure.Persistence;

public class DatabaseOptions
{
    /// <summary>Creates or updates the tables at startup. Leave off in production if you run the SQL scripts.</summary>
    public bool ApplyMigrations { get; set; }

    /// <summary>Adds the starting list of services when there are none.</summary>
    public bool SeedServices { get; set; }

    /// <summary>Opens example slots for the next two weeks when there are none. For development only.</summary>
    public bool SeedSampleSlots { get; set; }

    /// <summary>Used once, to create the first admin when there is no admin yet.</summary>
    public string AdminEmail { get; set; } = "";
    public string AdminPassword { get; set; } = "";
}

public class DatabaseInitializer(
    AppDbContext db, SlotService slots, IPasswordService passwords, IOptions<DatabaseOptions> options,
    TimeProvider clock, ILogger<DatabaseInitializer> logger)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        var settings = options.Value;
        if (settings.ApplyMigrations) await db.Database.MigrateAsync(ct);
        if (settings.SeedServices && !await db.Services.AnyAsync(ct))
        {
            db.Services.AddRange(SeedData.Services());
            await db.SaveChangesAsync(ct);
        }
        if (settings.SeedSampleSlots && !await db.TimeSlots.AnyAsync(ct)) await AddSampleSlotsAsync(ct);
        if (settings.AdminEmail.Length > 0) await AddFirstAdminAsync(settings, ct);
    }

    private async Task AddSampleSlotsAsync(CancellationToken ct)
    {
        var tomorrow = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(1);
        foreach (var id in await db.Services.Select(s => s.Id).ToListAsync(ct))
        {
            await slots.CreateAsync(new CreateSlotsRequest
            {
                ServiceId = id,
                FromDate = tomorrow,
                ToDate = tomorrow.AddDays(13),
                Days = [.. Enum.GetValues<DayOfWeek>().Where(d => d != DayOfWeek.Sunday)],
                Times = [new(8, 0), new(10, 0), new(11, 30), new(13, 0), new(15, 0), new(16, 30), new(18, 0)],
                Capacity = 2
            }, ct);
        }
    }

    private async Task AddFirstAdminAsync(DatabaseOptions settings, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, ct)) return;
        if (settings.AdminPassword.Length < 10)
            throw new InvalidOperationException("Database:AdminPassword must have at least 10 characters.");

        db.Users.Add(new User
        {
            FullName = "Administrator",
            Email = AuthService.NormalizeEmail(settings.AdminEmail),
            Phone = "0000000000",
            PasswordHash = passwords.Hash(settings.AdminPassword),
            Role = UserRole.Admin,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Created the first admin account.");
    }
}
