using Microsoft.EntityFrameworkCore;
using SmartParking.Models;

namespace SmartParking.Services;

public record Availability(int Total, int Free, int Held, int Inside, int Blocked,
    int Unreachable, bool Verified, IReadOnlyList<ParkingMapCell> Candidates)
{
    public string Label => Verified ? (Free == 0 ? "Hết chỗ" : $"Còn {Free}/{Total} suất") : "Đang xác minh";

    public static Availability For(ParkingLot lot, DateTime utc)
    {
        var inside = lot.Sessions.Where(s => s.Status is SessionStatuses.Parking or SessionStatuses.Paid).ToList();
        int held = lot.Reservations.Count(r => r.Active(utc));
        if (!lot.UsesMap)
        {
            int n = lot.Capacity ?? 0;
            return new(n, Math.Max(0,n-inside.Count-held),held,inside.Count,0,0,n>0 && n>=inside.Count+held,[]);
        }

        var reachable = Reachable(lot);
        var assigned = inside.Where(s => s.SlotId.HasValue).Select(s => s.SlotId!.Value).ToHashSet();
        var freeSlots = reachable.Where(c => c.Status == SlotStatuses.Available && !assigned.Contains(c.Id)).ToList();
        int unreachable = lot.MapCells.Count(c => c.CellType == MapCellTypes.Slot) - reachable.Count;
        int unassigned = inside.Count(s => !s.SlotId.HasValue);
        bool mismatch = reachable.Any(c => c.Status == SlotStatuses.Occupied && !assigned.Contains(c.Id)) && unassigned > 0;
        int available = freeSlots.Count - unassigned - held;
        bool verified = reachable.Count > 0 && !mismatch && available >= 0 &&
            assigned.All(id => reachable.Any(c => c.Id == id && c.Status != SlotStatuses.Maintenance));
        return new(reachable.Count,verified ? available : 0,held,inside.Count,
            reachable.Count - freeSlots.Count - assigned.Count,unreachable,verified,freeSlots);
    }

    // Breadth-first search stops at a slot. It never crosses another parked car.
    public static List<ParkingMapCell> Reachable(ParkingLot lot)
    {
        var grid = lot.MapCells.Where(c => c.Floor>0 && c.Row>=0 && c.Row<lot.MapRows && c.Col>=0 && c.Col<lot.MapCols)
            .ToDictionary(c => (c.Floor,c.Row,c.Col));
        var seen = new HashSet<(int,int,int)>();
        var queue = new Queue<ParkingMapCell>();
        var result = new List<ParkingMapCell>();
        var start = grid.Values.OrderBy(c => c.Id).FirstOrDefault(c => c.CellType == MapCellTypes.Entrance);
        if (start == null) return result;
        queue.Enqueue(start);
        while (queue.TryDequeue(out var c))
        {
            var (f,r,k)=(c.Floor,c.Row,c.Col);
            if (!seen.Add((f,r,k))) continue;
            if (c.CellType == MapCellTypes.Slot) { result.Add(c); continue; }
            if (c.CellType is not (MapCellTypes.Road or MapCellTypes.Entrance or MapCellTypes.RampUp or MapCellTypes.RampDown)) continue;
            foreach (var pos in new[] {(f,r,k+1),(f,r+1,k),(f,r,k-1),(f,r-1,k)})
                if (grid.TryGetValue(pos,out var next) && !seen.Contains(pos)) queue.Enqueue(next);
            if (c.CellType == MapCellTypes.RampUp && grid.TryGetValue((f+1,r,k),out var up) && up.CellType==MapCellTypes.RampDown) queue.Enqueue(up);
            if (c.CellType == MapCellTypes.RampDown && grid.TryGetValue((f-1,r,k),out var down) && down.CellType==MapCellTypes.RampUp) queue.Enqueue(down);
        }
        return result;
    }

    private static bool ParseHours(string? hours, out TimeOnly from, out TimeOnly to)
    {
        from = to = default;
        var parts = hours?.Split('-', StringSplitOptions.TrimEntries);
        return parts?.Length == 2 &&
            TimeOnly.TryParseExact(parts[0], "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out from) &&
            TimeOnly.TryParseExact(parts[1], "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out to) &&
            from != to;
    }

    public static string NormalizeHours(string? hours)
    {
        if (hours?.Trim() == "24/7") return "24/7";
        if (!ParseHours(hours, out var from, out var to))
            throw new ParkingRule("Chọn 24/7 hoặc nhập hai giờ khác nhau theo mẫu 06:00 - 23:00.");
        return FormattableString.Invariant($"{from:HH:mm} - {to:HH:mm}");
    }

    public static bool Open(string hours, DateTime now, int minutes = 0) =>
        Covers(hours, now, now.AddMinutes(minutes));

    public static bool Covers(string hours, DateTime now, DateTime until)
    {
        if (hours.Trim() == "24/7") return true;
        if (!ParseHours(hours, out var from, out var to)) return false;
        var start = now.Date + from.ToTimeSpan();
        if (now < start) start = start.AddDays(-1);
        var end = start.Date + to.ToTimeSpan();
        if (to < from) end = end.AddDays(1);
        return now >= start && now < end && until <= end;
    }

    public static void ProtectReservations(ParkingLot lot, string hours, DateTime utc)
    {
        if (hours == lot.OpenHours) return;
        foreach (var hold in lot.Reservations.Where(r => r.Active(utc)))
        {
            if (hold.Status == Reservation.Arrived ||
                !Covers(hours, utc.ToLocalTime(), DateTime.SpecifyKind(hold.ExpiresUtc, DateTimeKind.Utc).ToLocalTime()))
                throw new ParkingRule("Giờ mới ảnh hưởng đến suất đang giữ hoặc xe đã đến. Hãy xử lý các suất này trước khi đổi giờ.");
        }
    }

    public static bool CanAdmit(ParkingLot lot, Reservation? hold, DateTime utc)
    {
        if (lot.Status != ParkingLotStatuses.Approved) return false;
        if (hold?.Status == Reservation.Arrived && hold.ExpiresUtc <= utc) return false;
        if (Open(lot.OpenHours, utc.ToLocalTime())) return true;
        return hold?.Status == Reservation.Arrived && hold.ArrivedUtc.HasValue && hold.ExpiresUtc > utc &&
            Open(lot.OpenHours, DateTime.SpecifyKind(hold.ArrivedUtc.Value, DateTimeKind.Utc).ToLocalTime());
    }
}

public static class LotQuery
{
    public static Task<List<string>> UnstaffedNamesAsync(this IQueryable<ParkingLot> lots, IQueryable<User> users) =>
        lots.Where(l => l.Status == ParkingLotStatuses.Approved &&
                !users.Any(u => u.Role == UserRoles.Staff && u.IsActive && u.ParkingLotId == l.Id))
            .OrderBy(l => l.Name).Select(l => l.Name).ToListAsync();

    public static IQueryable<ParkingLot> WithCapacity(this IQueryable<ParkingLot> lots) => lots.AsSplitQuery()
        .Include(l=>l.MapCells)
        .Include(l=>l.Sessions.Where(s=>s.Status==SessionStatuses.Parking || s.Status==SessionStatuses.Paid))
        .Include(l=>l.Reservations.Where(r=>r.Status==Reservation.Held || r.Status==Reservation.Arrived));
}
