using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

// Baseline starts at the first observation. Never project today's layout into the past.
public sealed class CapacityHistory(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(db, ct);
        await RecordAsync(db, null, ct);
        await tx.CommitAsync(ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    internal static Task LockAsync(AppDbContext db, CancellationToken ct = default) =>
        db.Database.ExecuteSqlRawAsync("""
            DECLARE @rc int;
            EXEC @rc = sys.sp_getapplock @Resource=N'SmartParking.capacity', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000;
            IF @rc < 0 THROW 51000, 'Parking is busy', 1;
            """, ct);

    internal static int[] ChangedLots(AppDbContext db)
    {
        var ids = db.ChangeTracker.Entries<ParkingLot>()
            .Where(e => e.Property(l => l.Capacity).IsModified || e.Property(l => l.Status).IsModified ||
                e.Property(l => l.UsesMap).IsModified || e.Property(l => l.MapRows).IsModified || e.Property(l => l.MapCols).IsModified)
            .Select(e => e.Entity.Id);
        return ids.Concat(db.ChangeTracker.Entries<ParkingMapCell>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity.ParkingLotId)).Distinct().ToArray();
    }

    internal static async Task RecordAsync(AppDbContext db, int[]? ids, CancellationToken ct = default)
    {
        if (ids is { Length: 0 }) return;
        var query = db.ParkingLots.AsNoTracking().Where(l =>
            l.Status == ParkingLotStatuses.Approved || l.Status == ParkingLotStatuses.Suspended);
        if (ids != null) query = query.Where(l => ids.Contains(l.Id));
        var last = await query.Select(l => new { l.Id, Spaces = db.CapacityPoints
            .Where(p => p.ParkingLotId == l.Id).OrderByDescending(p => p.EffectiveUtc).ThenByDescending(p => p.Id)
            .Select(p => (int?)p.Spaces).FirstOrDefault() }).ToDictionaryAsync(l => l.Id, l => l.Spaces, ct);
        var lots = await query.WithCapacity().ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var lot in lots)
        {
            var state = Availability.For(lot, now);
            var spaces = Math.Max(0, state.Total - state.Blocked);
            if (last[lot.Id] != spaces)
                db.CapacityPoints.Add(new CapacityPoint { ParkingLotId = lot.Id, EffectiveUtc = now, Spaces = spaces });
        }
        if (db.ChangeTracker.Entries<CapacityPoint>().Any(e => e.State == EntityState.Added))
            await db.SaveChangesAsync(ct);
    }
}
