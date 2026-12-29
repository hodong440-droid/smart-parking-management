using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed class ReservationExpiryService(IServiceScopeFactory scopes, ILogger<ReservationExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var utc = DateTime.UtcNow;
                if (await db.Reservations.AnyAsync(r => r.Status == Reservation.Held && r.ExpiresUtc <= utc && r.DepositStatus == Reservation.DepositHeld, stoppingToken))
                    await scope.ServiceProvider.GetRequiredService<ParkingOperations>().Write(() => Task.FromResult(true));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Không thể xử lý hết hạn đặt cọc."); }
        }
    }
}
