using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public record HourUsage(int Hour, int Entries, decimal CarMinutes, decimal? SpaceMinutes)
{
    public decimal? Percent => SpaceMinutes > 0 ? 100m * CarMinutes / SpaceMinutes.Value : null;
}
public record LotUsage(int Id, string Name, List<HourUsage> Hours)
{
    public decimal? Percent => Hours.All(h => h.SpaceMinutes.HasValue) && Hours.Sum(h => h.SpaceMinutes) > 0
        ? 100m * Hours.Sum(h => h.CarMinutes) / Hours.Sum(h => h.SpaceMinutes) : null;
    public HourUsage? Peak => Hours.Where(h => h.Percent > 0).OrderByDescending(h => h.Percent).FirstOrDefault();
}
public record UsageDay(DateTime Day, DateTime Until, int? Selected, List<LotUsage> Lots,
    List<LotUsage> Options);

public sealed class OccupancyReport(AppDbContext db)
{
    // Sessions use legacy Vietnam wall time. Capacity events use UTC.
    public async Task<UsageDay?> GetAsync(int ownerId, int? lotId, DateTime day, DateTime now, CancellationToken ct)
    {
        var options = await db.ParkingLots.AsNoTracking().Where(l => l.OwnerId == ownerId &&
                (l.Status == ParkingLotStatuses.Approved || l.Status == ParkingLotStatuses.Suspended))
            .OrderBy(l => l.Name).Select(l => new { l.Id, l.Name }).ToListAsync(ct);
        var selected = options.Where(l => lotId == null || l.Id == lotId).ToList();
        if (lotId.HasValue && selected.Count == 0) return null;
        var ids = selected.Select(l => l.Id).ToArray();
        var end = day == now.Date ? now : day.AddDays(1);
        var utcStart = day.AddHours(-7);
        var utcEnd = end.AddHours(-7);
        var history = db.CapacityPoints.AsNoTracking().Where(p => ids.Contains(p.ParkingLotId));
        var baseline = history.Where(p => p.EffectiveUtc <= utcStart).GroupBy(p => p.ParkingLotId)
            .Select(g => g.OrderByDescending(p => p.EffectiveUtc).ThenByDescending(p => p.Id).First());
        var points = await baseline.ToListAsync(ct);
        points.AddRange(await history.Where(p => p.EffectiveUtc > utcStart && p.EffectiveUtc < utcEnd)
            .OrderBy(p => p.EffectiveUtc).ThenBy(p => p.Id).ToListAsync(ct));
        var sessions = await db.ParkingSessions.AsNoTracking().Where(s => ids.Contains(s.ParkingLotId) &&
            s.CheckInAt < end && (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid ||
                (s.Status == SessionStatuses.Completed && s.CheckOutAt > day)))
            .Select(s => new { s.ParkingLotId, s.CheckInAt, s.CheckOutAt }).ToListAsync(ct);
        var byLot = sessions.ToLookup(s => s.ParkingLotId);
        var timelines = points.ToLookup(p => p.ParkingLotId);
        var result = new List<LotUsage>();
        foreach (var lot in selected)
        {
            var cars = new decimal[24];
            var spaces = new decimal[24];
            var entries = new int[24];
            foreach (var visit in byLot[lot.Id])
            {
                if (visit.CheckInAt >= day) entries[visit.CheckInAt.Hour]++;
                Accumulate(cars, visit.CheckInAt, visit.CheckOutAt ?? end, 1);
            }
            var line = timelines[lot.Id].ToList();
            for (var i = 0; i < line.Count; i++)
                Accumulate(spaces, line[i].EffectiveUtc.AddHours(7),
                    i+1 < line.Count ? line[i+1].EffectiveUtc.AddHours(7) : end, line[i].Spaces);
            var hours = new List<HourUsage>();
            for (int h = 0; h < 24 && day.AddHours(h) < end; h++)
            {
                var covered = line.Count > 0 && line[0].EffectiveUtc <= utcStart.AddHours(h);
                hours.Add(new(h, entries[h], cars[h], covered ? spaces[h] : null));
            }
            result.Add(new(lot.Id, lot.Name, hours));
        }
        return new(day, end, lotId, result, options.Select(l => new LotUsage(l.Id, l.Name, [])).ToList());

        void Accumulate(decimal[] buckets, DateTime start, DateTime stop, int weight)
        {
            if (start < day) start = day;
            if (stop > end) stop = end;
            while (start < stop)
            {
                var boundary = day.AddHours(start.Hour + 1);
                var next = stop < boundary ? stop : boundary;
                buckets[start.Hour] += weight * (decimal)(next - start).Ticks / TimeSpan.TicksPerMinute;
                start = next;
            }
        }
    }
}
