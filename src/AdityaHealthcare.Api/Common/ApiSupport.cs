using System.Security.Claims;
using AdityaHealthcare.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AdityaHealthcare.Api.Common;

public static class Policies
{
    public const string Staff = "Staff";
    public const string Admin = "Admin";
}

public static class RateLimits
{
    public const string Sensitive = "sensitive";
    public const string Forms = "forms";
}

public static class UserExtensions
{
    public static int GetId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue("sub") ?? throw new InvalidOperationException("The token has no user id."));
}

public class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await db.Database.CanConnectAsync(ct) ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("No database connection.");
}
