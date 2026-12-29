using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public record PlanUsage(int Lots, int Slots, int Lanes, int Staff)
{
    // Count configured resources, including temporarily unavailable slots and devices.
    public static Task<Dictionary<int, PlanUsage>> LoadAsync(AppDbContext db, IEnumerable<int> ids)
    {
        var keys = ids.ToArray();
        return db.ParkingLots.AsNoTracking().Where(l => keys.Contains(l.Id))
            .Select(l => new {
                l.Id,
                Lots = db.ParkingLots.Count(p => p.OwnerId == l.OwnerId),
                Slots = l.UsesMap ? l.MapCells.Count(c => c.CellType == MapCellTypes.Slot) : (l.Capacity ?? 0),
                Lanes = l.Devices.Count(d => d.DeviceType == DeviceTypes.CameraAnpr && (l.UsesMap || d.Gate != null)),
                Staff = l.StaffMembers.Count()
            })
            .ToDictionaryAsync(x => x.Id, x => new PlanUsage(x.Lots, x.Slots, x.Lanes, x.Staff));
    }

    public string? Warning(ServicePackage? package)
    {
        if (package is null) return null;
        var over = new List<string>();
        if (Lots > package.MaxParkingLots) over.Add($"{Lots}/{package.MaxParkingLots} bãi của chủ (dự kiến)");
        if (Slots > package.MaxSlotsPerLot) over.Add($"{Slots}/{package.MaxSlotsPerLot} ô tại bãi (dự kiến)");
        if (Lanes > package.MaxLanes) over.Add($"{Lanes}/{package.MaxLanes} làn camera");
        if (Staff > package.MaxStaff) over.Add($"{Staff}/{package.MaxStaff} tài khoản nhân viên");
        return over.Count == 0 ? null :
            "Vượt hạn mức gói với " + string.Join(", ", over) + ". Dữ liệu hiện có được giữ nguyên.";
    }
}
