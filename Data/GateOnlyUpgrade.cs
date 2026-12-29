using Microsoft.EntityFrameworkCore;
using SmartParking.Models;
using SmartParking.Services;
using System.Text.RegularExpressions;

namespace SmartParking.Data;

/// <summary>Non-destructive retirement of per-bay monitoring. Explicit database identity required.</summary>
public static class GateOnlyUpgrade
{
    public static async Task RunAsync(AppDbContext db, bool development, string? expectedDb, bool apply, bool allowLocal)
    {
        var name = db.Database.GetDbConnection().Database;
        if (!development || !string.Equals(name, expectedDb, StringComparison.OrdinalIgnoreCase) ||
            !(Regex.IsMatch(name, "^SmartParking_Test_[A-Za-z0-9_]+$") || (name == "SmartParking_Local" && (!apply || allowLocal))))
            throw new InvalidOperationException("D17 chỉ chạy trên SQL thử đã xác minh hoặc Local được duyệt rõ ràng.");
        await using var tx=await db.Database.BeginTransactionAsync();
        await CapacityHistory.LockAsync(db);
        var utc=DateTime.UtcNow;
        var lots=await db.ParkingLots.WithCapacity().Include(l=>l.Devices).ThenInclude(d=>d.Gate).ToListAsync();
        foreach(var lot in lots)
        {
            var old=Availability.For(lot,utc);
            // Count reachable physical places, but never silently increase for inaccessible/maintenance cells.
            var capacity=lot.UsesMap ? Availability.Reachable(lot).Count(c=>c.Status!=SlotStatuses.Maintenance) : lot.Capacity??0;
            var occupied=lot.Sessions.Count;
            var held=lot.Reservations.Count(r=>r.Active(utc));
            if (capacity<=0 || capacity<occupied+held)
                throw new InvalidOperationException($"Bãi #{lot.Id} không thể chuyển an toàn: capacity={capacity}, xe={occupied}, giữ={held}.");
            var gateCameraCount=lot.Devices.Count(d=>d.DeviceType==DeviceTypes.CameraAnpr && d.Gate!=null && (d.Gate.Direction=="IN"||d.Gate.Direction=="OUT"));
            var retired=lot.Devices.Where(d=>d.Gate==null || d.DeviceType!=DeviceTypes.CameraAnpr).ToList();
            Console.WriteLine($"D17 lot={lot.Id} total={old.Total}->{capacity} inside={occupied} held={held} free={old.Free}->{capacity-occupied-held} gateCameras={gateCameraCount} archiveNonGate={retired.Count}");
            if (!apply) continue;
            lot.UsesMap=false;
            lot.AiSlotMonitoringEnabled=false;
            lot.Capacity=capacity;
            foreach(var d in retired.Where(d=>d.Status!=DeviceStatuses.Offline)) d.Status=DeviceStatuses.Offline;
            var rois=await db.SlotCameraRois.Where(r=>r.ParkingLotId==lot.Id&&r.IsActive).ToListAsync();
            foreach(var r in rois) r.IsActive=false;
        }
        if (apply)
        {
            await db.SaveChangesAsync();
            await CapacityHistory.RecordAsync(db,null);
            await tx.CommitAsync();
        }
        else await tx.RollbackAsync();
        Console.WriteLine($"D17 {(apply?"APPLY":"PREVIEW")} {name}; retained map cells, observations, all session/payment/hold history.");
    }
}
