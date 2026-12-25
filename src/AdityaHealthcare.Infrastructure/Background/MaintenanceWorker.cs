using AdityaHealthcare.Application.Auth;
using AdityaHealthcare.Application.Bookings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AdityaHealthcare.Infrastructure.Background;

/// <summary>Every minute, gives back slots of unpaid bookings and removes expired sign-in tokens.</summary>
public class MaintenanceWorker(IServiceScopeFactory scopes, ILogger<MaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var released = await scope.ServiceProvider.GetRequiredService<BookingService>().ReleaseUnpaidAsync(stoppingToken);
                if (released > 0) logger.LogInformation("Released {Count} unpaid bookings.", released);
                await scope.ServiceProvider.GetRequiredService<AuthService>().DeleteExpiredTokensAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Maintenance failed. It will run again in a minute.");
            }
        }
    }
}
