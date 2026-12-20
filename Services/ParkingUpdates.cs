using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed class CapacityHub : Hub { }

[Authorize(Roles = UserRoles.Admin + "," + UserRoles.Owner + "," + UserRoles.Staff)]
public sealed class DashboardHub(AppDbContext db) : Hub
{
    internal static string Group(int id) => $"lot-{id}";

    public override async Task OnConnectedAsync()
    {
        var principal = Context.User!;
        if (principal.IsInRole(UserRoles.Admin))
            await Groups.AddToGroupAsync(Context.ConnectionId, "admin");
        else
        {
            var ids = await DashboardLots.For(db, principal).Select(l => l.Id).ToListAsync(Context.ConnectionAborted);
            foreach (var lot in ids)
                await Groups.AddToGroupAsync(Context.ConnectionId, Group(lot));
        }
        await base.OnConnectedAsync();
    }
}

internal static class DashboardLots
{
    public static IQueryable<ParkingLot> For(AppDbContext db, ClaimsPrincipal user)
    {
        var id = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var lots = db.ParkingLots.AsNoTracking();
        if (user.IsInRole(UserRoles.Admin)) return lots;
        if (user.IsInRole(UserRoles.Owner)) return lots.Where(l => l.OwnerId == id);
        return lots.Where(l => db.Users.Any(u => u.Id == id && u.IsActive &&
            u.Role == UserRoles.Staff && u.ParkingLotId == l.Id));
    }
}

// Scoped to one unit of work. A notification only invalidates a snapshot.
public sealed class ParkingUpdates(IHubContext<CapacityHub> capacity, IHubContext<DashboardHub> dashboard,
    ILogger<ParkingUpdates> logger)
{
    private readonly HashSet<int> lots = [];
    private bool publicChange;

    private Guid? pendingTransaction;
    private readonly HashSet<string> readers = [];

    internal void Capture(IEnumerable<EntityEntry> entries, Guid? transaction)
    {
        // A failed write may be followed by a new operation in the same request.
        if (!transaction.HasValue || transaction != pendingTransaction)
        {
            lots.Clear();
            readers.Clear();
            publicChange = false;
            pendingTransaction = transaction;
        }
        foreach (var entry in entries)
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached) continue;
            switch (entry.Entity)
            {
                case Reservation hold:
                    lots.Add(hold.ParkingLotId);
                    publicChange = true;
                    break;
                case ParkingSession session:
                    var status = entry.Property(nameof(ParkingSession.Status));
                    var moved = entry.Property(nameof(ParkingSession.SlotId)).IsModified;
                    if (entry.State == EntityState.Modified && !status.IsModified && !moved &&
                        !entry.Property(nameof(ParkingSession.AmountPaid)).IsModified) break;
                    lots.Add(session.ParkingLotId);
                    publicChange |= moved || entry.State != EntityState.Modified ||
                        session.Status is not (SessionStatuses.Paid or SessionStatuses.Parking);
                    break;
                case ParkingMapCell cell:
                    lots.Add(cell.ParkingLotId);
                    publicChange = true;
                    break;
                case ParkingLot lot:
                    lots.Add(lot.Id);
                    publicChange |= lot.Status == ParkingLotStatuses.Approved ||
                        entry.Property(nameof(ParkingLot.Status)).IsModified;
                    break;
                case AlertRead read:
                    readers.Add(read.UserId.ToString());
                    break;
                case Incident incident:
                    lots.Add(incident.ParkingLotId);
                    break;
                case ServiceRenewal renewal:
                    lots.Add(renewal.ParkingLotId);
                    break;
            }
        }
    }

    internal async Task PublishAsync()
    {
        if (lots.Count == 0 && readers.Count == 0) return;
        var groups = lots.Count == 0 ? [] : lots.Select(DashboardHub.Group).Append("admin").ToArray();
        var users = readers.ToArray();
        readers.Clear();
        var broadcast = publicChange;
        lots.Clear();
        publicChange = false;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await Task.WhenAll(
                groups.Length == 0 ? Task.CompletedTask : dashboard.Clients.Groups(groups).SendAsync("Changed", timeout.Token),
                users.Length == 0 ? Task.CompletedTask : dashboard.Clients.Users(users).SendAsync("Changed", timeout.Token),
                broadcast ? capacity.Clients.All.SendAsync("Changed", timeout.Token) : Task.CompletedTask);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không phát được thông báo sau khi lưu. Các trang sẽ kiểm tra lại định kỳ.");
        }
    }
}
