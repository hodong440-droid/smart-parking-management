using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public class StaleSessionCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<StaleSessionCleanupService> _logger;

    public StaleSessionCleanupService(IServiceScopeFactory scopeFactory, ILogger<StaleSessionCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupStaleSessionsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi chạy job dọn phiên gửi xe bị treo.");
            }

            await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
        }
    }

    public async Task<int> CleanupStaleSessionsAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.Now;
        var cutoff = now.AddDays(-GateReading.RetentionDays);
        await db.GateReadings.Where(r => r.Session.CheckOutAt <= cutoff).ExecuteDeleteAsync(ct);
        var utc = DateTime.UtcNow;
        var openSessions = await db.ParkingSessions
            .Include(s => s.ParkingLot)
            .Where(s => !s.NeedsReview && (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
            .ToListAsync(ct);

        var openStaleTargets = (await db.Incidents
            .Where(i => i.Kind == IncidentKinds.StaleSession && i.TargetType == "ParkingSession" &&
                (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress))
            .Select(i => i.TargetId)
            .ToListAsync(ct)).ToHashSet();

        int flagged = 0;
        foreach (var s in openSessions)
        {
            var staleHours = s.ParkingLot?.StaleSessionHours ?? 24;
            if ((now - s.CheckInAt).TotalHours >= staleHours)
            {
                s.NeedsReview = true;
                s.UpdatedAt = now;
                if (!openStaleTargets.Contains(s.Id))
                {
                    db.Incidents.Add(new Incident
                    {
                        ParkingLotId = s.ParkingLotId,
                        Kind = IncidentKinds.StaleSession,
                        TargetType = "ParkingSession",
                        TargetId = s.Id,
                        Status = IncidentStatuses.Open,
                        Summary = $"Lượt #{s.Id} · Biển {s.LicensePlateNormalized} đỗ quá ngưỡng {staleHours}h",
                        CreatedUtc = utc
                    });
                    openStaleTargets.Add(s.Id);
                }
                flagged++;
            }
        }

        if (flagged > 0)
        {
            await db.SaveChangesAsync(ct);
            _logger.LogInformation("Đã đánh dấu cần kiểm tra {Count} phiên treo.", flagged);
        }

        return flagged;
    }
}
