using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public record RestoreResult(Guid Run, int Sessions, int Holds, int Payments, decimal Amount);

public sealed class SimulationRestore(AppDbContext db, SimulationGate gate)
{
    internal async Task<RestoreResult?> ApplyAsync(Guid run, int actor)
    {
        if (!gate.Enabled || run == Guid.Empty) return null;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await CapacityHistory.LockAsync(db);
        if (!await gate.VerifiedAsync(db)) return null;

        // Only the simulator records these events. A user-editable session note is not proof of origin.
        var log = await db.AuditEvents.AsNoTracking().Where(e => e.CorrelationId == run &&
            (e.Action == "Simulation.Entry" || e.Action == "Simulation.Hold" || e.Action == "Simulation.Restore"))
            .ToListAsync();
        if (log.Count == 0 || log.Any(e => e.Action == "Simulation.Restore") ||
            log[0].ParkingLotId is not int lotId || log.Any(e => e.ParkingLotId != lotId)) return null;
        if (!await db.ParkingLots.AnyAsync(l => l.Id == lotId && l.DemoLocation && l.Status == ParkingLotStatuses.Approved))
            return null;

        var ids = log.Where(e => e.Action == "Simulation.Entry").Select(e => e.TargetId).ToArray();
        var held = log.Where(e => e.Action == "Simulation.Hold").Select(e => e.TargetId).ToArray();
        var visits = await db.ParkingSessions.Where(s => s.ParkingLotId == lotId && ids.Contains(s.Id))
            .Include(s => s.Transactions).ToListAsync();
        var holds = await db.Reservations.Where(h => h.ParkingLotId == lotId && held.Contains(h.Id)).ToListAsync();
        if (visits.Count != ids.Length || holds.Count != held.Length ||
            holds.Any(h => !h.IsDemo || h.PhoneKey != $"demo-{run:N}-{h.Plate}" ||
                (h.SessionId.HasValue && !ids.Contains(h.SessionId.Value)))) return null;

        var payments = visits.SelectMany(s => s.Transactions).ToList();
        if (payments.Any(t => !t.IsSimulated) ||
            await db.Reservations.AnyAsync(h => h.SessionId.HasValue && ids.Contains(h.SessionId.Value) && !held.Contains(h.Id)) ||
            await db.Incidents.AnyAsync(i => (i.TargetType == "ParkingSession" && ids.Contains(i.TargetId)) ||
                (i.TargetType == "Reservation" && held.Contains(i.TargetId)))) return null;

        var result = new RestoreResult(run, visits.Count, holds.Count, payments.Count,
            payments.Where(t => t.Status == PaymentStatuses.Completed).Sum(t => t.Amount));
        db.Reservations.RemoveRange(holds);
        db.ParkingSessions.RemoveRange(visits);
        await db.SaveChangesAsync();
        await db.RecordRestoreAsync(run, lotId, actor, visits.Count, holds.Count);
        await tx.CommitAsync();
        if (db.Updates != null) await db.Updates.PublishAsync();
        return result;
    }
}
