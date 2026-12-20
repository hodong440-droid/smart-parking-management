using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed record ParkingAlert(int LotId, string Lot, string Kind, string Title, string Detail,
    string Revision, bool IsRead);

public sealed class ParkingAlerts(AppDbContext db)
{
    public async Task<List<ParkingAlert>> ListAsync(ClaimsPrincipal user, int? lotId, CancellationToken ct)
    {
        var scope = DashboardLots.For(db, user).Where(l => l.Status == ParkingLotStatuses.Approved ||
            l.Status == ParkingLotStatuses.Suspended);
        if (lotId.HasValue) scope = scope.Where(l => l.Id == lotId.Value);
        var lots = await scope.WithCapacity().OrderBy(l => l.Name).ToListAsync(ct);
        return await FromLotsAsync(user, lots, ct);
    }

    internal async Task<List<ParkingAlert>> FromLotsAsync(ClaimsPrincipal user, List<ParkingLot> authorized, CancellationToken ct)
    {
        var lots = authorized.Where(l => l.Status is ParkingLotStatuses.Approved or ParkingLotStatuses.Suspended).ToList();
        var ids = lots.Select(l => l.Id).ToList();
        if (ids.Count == 0) return [];
        var open = await db.Incidents.AsNoTracking().Where(i => ids.Contains(i.ParkingLotId) &&
            i.Status != IncidentStatuses.Resolved && i.Kind == IncidentKinds.CapacityMismatch)
            .OrderBy(i => i.Id).Select(i => new { i.ParkingLotId, i.Version }).ToListAsync(ct);
        var actor = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var reads = await db.AlertReads.AsNoTracking().Where(a => a.UserId == actor && ids.Contains(a.ParkingLotId))
            .ToDictionaryAsync(a => (a.ParkingLotId, a.Kind), a => a.Revision, ct);
        var alerts = new List<ParkingAlert>();
        var now = DateTime.UtcNow;
        foreach (var lot in lots)
        {
            void Add(string kind, string title, string detail, string signature)
            {
                var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signature)));
                alerts.Add(new(lot.Id, lot.Name, kind, title, detail, revision,
                    reads.GetValueOrDefault((lot.Id, kind)) == revision));
            }
            var overdue = lot.Reservations.Where(r => r.Status == Reservation.Arrived && r.ExpiresUtc <= now)
                .Select(r => r.Id).Order().ToList();
            if (overdue.Count > 0)
                Add("overdue", "Suất đến cổng quá hạn",
                    $"{overdue.Count} suất vẫn đang giữ chỗ. Xác minh xe đã vào trước khi trả suất.", string.Join(",", overdue));

            var state = Availability.For(lot, now);
            var incidents = open.Where(i => i.ParkingLotId == lot.Id).ToList();
            var usable = state.Total - state.Blocked;
            var occupancy = $"{state.Free}/{usable}:" +
                string.Join(",", lot.Sessions.Select(s => s.Id).Order()) + ":" +
                string.Join(",", lot.Reservations.Where(r => r.Active(now)).Select(r => r.Id).Order());
            if (!state.Verified || incidents.Count > 0)
            {
                Add("mismatch", "Cần đối chiếu sức chứa", incidents.Count > 0
                    ? $"{incidents.Count} sự cố chênh lệch đang chờ xử lý. Kiểm tra lượt xe và ô đỗ."
                    : "Chưa xác minh được số chỗ. Kiểm tra sức chứa, sơ đồ và lượt xe.",
                    occupancy + ":" + state.Verified + ":" + string.Join(",", incidents.Select(i => i.Version)));
            }
            else if (lot.Status == ParkingLotStatuses.Approved)
            {
                if (state.Free == 0)
                    Add("full", "Bãi đã đầy", $"Không còn chỗ trống · {state.Inside} xe trong bãi · {state.Held} suất giữ.", occupancy);
                else if (state.Free * 10L <= usable)
                    Add("low", "Bãi sắp đầy", $"Còn {state.Free}/{usable} chỗ · {state.Held} suất giữ.", occupancy);
            }
        }
        return alerts.OrderBy(a => a.IsRead).ThenBy(a => a.Kind == "low").ToList();
    }
}
