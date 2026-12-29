using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SmartParking.Models;

namespace SmartParking.Data;

public partial class AppDbContext
{
    private readonly IHttpContextAccessor? _http;
    private readonly Guid _correlation = Guid.NewGuid();
    // Only set after the administrator's target was matched to this lot.
    internal int? AuditLotId { get; set; }
    internal Guid? SimulationRun { get; set; }

    private sealed record PendingAudit(EntityEntry Entry, AuditEvent Event);

    // Capture safe values before EF accepts changes. Resolve database-generated IDs after saving.
    private List<PendingAudit> CaptureChanges()
    {
        var request = _http?.HttpContext;
        var principal = request?.User;
        int? actor = int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        var role = principal?.FindFirstValue(ClaimTypes.Role) ?? "SYSTEM";
        var login = request?.Request.RouteValues["controller"]?.ToString() == "Account"
                    && request.Request.RouteValues["action"]?.ToString() == "Login";
        var pending = new List<PendingAudit>();
        foreach (var entry in ChangeTracker.Entries().ToArray())
        {
            bool added = entry.State == EntityState.Added;
            if (!added && entry.State != EntityState.Modified && entry.State != EntityState.Deleted) continue;
            if (entry.Entity is AuditEvent)
                throw new InvalidOperationException("Nhật ký chỉ được ghi bởi dịch vụ kiểm toán.");
            bool Changed(string field) => entry.Property(field).IsModified;
            var ev = new AuditEvent { ActorId = actor, ActorRole = role, CorrelationId = _correlation,
                TargetType = entry.Metadata.ClrType.Name };
            var details = new List<string>();
            // Never serialize an entity, a submitted form or arbitrary strings.
            void Diff(string field, string label)
            {
                if (!Changed(field)) return;
                var p = entry.Property(field);
                details.Add(FormattableString.Invariant($"{label} {p.OriginalValue ?? "—"} → {p.CurrentValue ?? "—"}"));
            }
            string SlotLabel(ParkingSession s) =>
                s.Slot is { } cell && cell.Id == s.SlotId && cell.ParkingLotId == s.ParkingLotId
                    ? $"Tầng {cell.Floor} · Ô {cell.SlotCode ?? $"#{cell.Id}"}"
                    : $"Ô #{s.SlotId}";
            // A separate event keeps the assignment even when entry also records a note.
            if (added && entry.Entity is ParkingSession { SlotId: not null } assigned)
                pending.Add(new PendingAudit(entry, new AuditEvent {
                    ActorId = actor, ActorRole = role, CorrelationId = _correlation,
                    TargetType = nameof(ParkingSession), ParkingLotId = assigned.ParkingLotId,
                    Action = "Session.Assign", Reason = "Gán ô khi nhận xe", Changes = SlotLabel(assigned)
                }));
            switch (entry.Entity)
            {
                case ParkingSession sample when added && SimulationRun.HasValue:
                    ev.ParkingLotId = sample.ParkingLotId;
                    ev.CorrelationId = SimulationRun.Value;
                    ev.Action = "Simulation.Entry";
                    ev.Reason = "Nhận xe mô phỏng";
                    break;
                case Reservation sampleHold when added && SimulationRun.HasValue && sampleHold.IsDemo:
                    ev.ParkingLotId = sampleHold.ParkingLotId;
                    ev.CorrelationId = SimulationRun.Value;
                    ev.Action = "Simulation.Hold";
                    ev.Reason = "Giữ suất mô phỏng";
                    break;
                case User user:
                    ev.ParkingLotId = AuditLotId ?? user.ParkingLotId;
                    if (added)
                    {
                        ev.Action = "User.Create";
                        ev.Reason = "Tạo tài khoản nội bộ";
                        break;
                    }
                    if (Changed(nameof(User.PasswordHash)) || Changed(nameof(User.IsActive)) ||
                        Changed(nameof(User.ParkingLotId)) || Changed(nameof(User.Role)))
                    {
                        user.SessionVersion = Guid.NewGuid();
                        entry.Property(nameof(User.SessionVersion)).IsModified = true;
                    }
                    if (Changed(nameof(User.PasswordHash)))
                    {
                        if (login)
                        {
                            ev.ActorId = user.Id;
                            ev.ActorRole = user.Role;
                            ev.Action = "User.Upgrade";
                            ev.Reason = "Nâng cấp định dạng sau đăng nhập hợp lệ";
                        }
                        else
                        {
                            ev.Action = actor == user.Id ? "User.Password" : "User.Reset";
                            ev.Reason = actor == user.Id ? "Người dùng đổi mật khẩu" : "Quản lý cấp lại mật khẩu";
                        }
                    }
                    else if (Changed(nameof(User.IsActive)))
                    {
                        ev.Action = user.IsActive ? "User.Unlock" : "User.Lock";
                        ev.Reason = "Thay đổi quyền đăng nhập";
                        Diff(nameof(User.IsActive), "Hoạt động");
                    }
                    else if (Changed(nameof(User.ParkingLotId)) || Changed(nameof(User.Shift)))
                    {
                        ev.Action = "User.Assign";
                        ev.Reason = "Cập nhật bãi hoặc ca trực";
                        Diff(nameof(User.ParkingLotId), "Bãi");
                    }
                    else
                    {
                        ev.Action = Changed(nameof(User.Role)) ? "User.Role" : "User.Profile";
                        ev.Reason = "Cập nhật thông tin tài khoản";
                    }
                    break;

                case ParkingLot lot:
                    if (added)
                    {
                        ev.Action = "Lot.Create";
                        ev.Reason = "Đăng ký bãi";
                        break;
                    }
                    Diff(nameof(ParkingLot.PricePerUnit), "Đơn giá (đ)");
                    Diff(nameof(ParkingLot.UnitMinutes), "Đơn vị (phút)");
                    Diff(nameof(ParkingLot.GraceMinutes), "Miễn (phút)");
                    Diff(nameof(ParkingLot.MaxDailyPrice), "Trần (đ)");
                    Diff(nameof(ParkingLot.ExitWindowMinutes), "Hạn ra (phút)");
                    if (details.Count > 0)
                    {
                        ev.Action = "Lot.Price";
                        ev.Reason = "Điều chỉnh biểu giá";
                    }
                    else if (Changed(nameof(ParkingLot.Status)))
                    {
                        ev.Action = "Lot.Status";
                        ev.Reason = "Cập nhật trạng thái bãi";
                        Diff(nameof(ParkingLot.Status), "Trạng thái");
                    }
                    else if (Changed(nameof(ParkingLot.ServicePackageId)) || Changed(nameof(ParkingLot.ServicePlanExpiresAt)))
                    {
                        ev.Action = "Lot.Plan";
                        ev.Reason = "Điều chỉnh gói hoặc thời hạn";
                        Diff(nameof(ParkingLot.ServicePackageId), "Gói");
                        Diff(nameof(ParkingLot.ServicePlanExpiresAt), "Hạn");
                    }
                    else
                    {
                        ev.Action = "Lot.Edit";
                        ev.Reason = "Cập nhật cấu hình bãi";
                        Diff(nameof(ParkingLot.Capacity), "Sức chứa");
                    }
                    break;
                case ParkingMapCell cell when Changed(nameof(ParkingMapCell.Status)):
                    ev.ParkingLotId = cell.ParkingLotId;
                    ev.Action = "Slot.Status";
                    ev.Reason = "Cập nhật trạng thái ô";
                    Diff(nameof(ParkingMapCell.Status), "Trạng thái");
                    break;
                case ParkingDevice device:
                    ev.ParkingLotId = device.ParkingLotId;
                    ev.Action = "Device.Edit";
                    Diff(nameof(ParkingDevice.Status), "Trạng thái");
                    ev.Reason = added ? "Thêm thiết bị" : entry.State == EntityState.Deleted ? "Xóa thiết bị" : "Cập nhật thiết bị";
                    break;
                case ServicePackage:
                    ev.Action = "Package.Edit";
                    ev.Reason = added ? "Tạo gói dịch vụ" : "Cập nhật gói dịch vụ";
                    Diff(nameof(ServicePackage.Price), "Giá (đ)");
                    Diff(nameof(ServicePackage.IsActive), "Hoạt động");
                    break;
                case Reservation hold when hold.Status == Reservation.Cancelled && actor.HasValue:
                    ev.ParkingLotId = hold.ParkingLotId;
                    ev.Action = "Hold.Release";
                    ev.Reason = "Nhân viên xử lý giải phóng suất giữ";
                    Diff(nameof(Reservation.Status), "Trạng thái");
                    break;
                case Incident incident:
                    if (!added)
                    {
                        incident.Version = Guid.NewGuid();
                        entry.Property(nameof(Incident.Version)).IsModified = true;
                    }
                    ev.ParkingLotId = incident.ParkingLotId;
                    ev.Action = added ? "Incident.Open"
                        : incident.Status == IncidentStatuses.Resolved ? "Incident.Resolve" : "Incident.Claim";
                    ev.Reason = added ? "Mở sự cố vận hành"
                        : incident.Status == IncidentStatuses.Resolved ? "Kết luận xử lý sự cố" : "Tiếp nhận kiểm tra sự cố";
                    details.Add($"{incident.Kind} · {incident.TargetType}#{incident.TargetId}");
                    if (!added) Diff(nameof(Incident.Status), "Trạng thái");
                    if (!string.IsNullOrEmpty(incident.Resolution)) details.Add($"Kết quả {incident.Resolution}");
                    break;
                case PaymentTransaction payment when added && payment.CollectedById != null:
                    ev.ParkingLotId = payment.Session!.ParkingLotId;
                    ev.Action = "Payment.Gate";
                    ev.Reason = "Ghi nhận thu tại cổng";
                    details.Add($"Lượt {payment.SessionId} · {payment.Method} · {payment.Amount:N0} đ");
                    break;
                case ServiceRenewal renewal when added:
                    ev.ParkingLotId = renewal.ParkingLotId;
                    ev.Action = renewal.Source == RenewalSources.DemoRenewal ? "Plan.Renew" : "Plan.Adjust";
                    ev.Reason = renewal.Source == RenewalSources.DemoRenewal
                        ? "Gia hạn gói dịch vụ mô phỏng"
                        : "Quản trị điều chỉnh thời hạn gói";
                    details.Add($"{renewal.Source} · Kỳ {renewal.Periods} · {renewal.Amount:N0} đ · Hạn {renewal.PreviousExpiresAt:yyyy-MM-dd} → {renewal.NewExpiresAt:yyyy-MM-dd}");
                    break;
                case ParkingSession session when !added && Changed(nameof(ParkingSession.SlotId)) &&
                    (session.Status == SessionStatuses.Parking || session.Status == SessionStatuses.Paid):
                    ev.ParkingLotId = session.ParkingLotId;
                    ev.Action = "Session.Slot";
                    ev.Reason = "Cập nhật ô đỗ của lượt gửi";
                    Diff(nameof(ParkingSession.SlotId), "Ô");
                    if (session.SlotId != null) details.Add(SlotLabel(session));
                    break;
                case ParkingSession session when session.NeedsReview && Changed(nameof(ParkingSession.NeedsReview)):
                    ev.ParkingLotId = session.ParkingLotId;
                    ev.Action = "Session.Review";
                    ev.Reason = "Lượt gửi vượt ngưỡng kiểm tra";
                    break;
                case ParkingSession session when session.Note != null && (added || Changed(nameof(ParkingSession.Note))):
                    ev.ParkingLotId = session.ParkingLotId;
                    ev.Action = "Session.Note";
                    ev.Reason = "Ghi nhận điều chỉnh tại cổng";
                    break;
                default:
                    continue;
            }
            ev.Changes = string.Join(" · ", details);
            pending.Add(new PendingAudit(entry, ev));
        }
        return pending;
    }

    internal Task RecordLoginAsync(int target, string action, int? actor, CancellationToken ct)
    {
        if (ChangeTracker.HasChanges()) throw new InvalidOperationException("Còn thay đổi chưa lưu.");
        AuditEvents.Add(new AuditEvent {
            ActorId = actor, ActorRole = actor.HasValue ? UserRoles.Admin : "SYSTEM",
            CorrelationId = Guid.NewGuid(), Action = action, TargetType = "Login", TargetId = target,
            Result = action is Services.LoginSecurity.Unlocked or Services.LoginSecurity.Success ? "SUCCESS" : "FAILED"
        });
        return base.SaveChangesAsync(true, ct);
    }

    internal async Task RecordRestoreAsync(Guid run, int lotId, int actor, int sessions, int holds)
    {
        AuditEvents.Add(new AuditEvent {
            ActorId = actor, ActorRole = UserRoles.Admin, ParkingLotId = lotId, CorrelationId = run,
            Action = "Simulation.Restore", TargetType = nameof(ParkingLot), TargetId = lotId,
            Reason = "Khôi phục dữ liệu diễn tập", Changes = $"{sessions} lượt · {holds} suất"
        });
        await base.SaveChangesAsync(true, CancellationToken.None);
    }

    // Synchronous SaveChanges is used only by the offline demo seeder.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        if (_http?.HttpContext != null || ChangeTracker.Entries<AuditEvent>().Any(e => e.State != EntityState.Unchanged))
            throw new InvalidOperationException("Thao tác trực tuyến phải dùng SaveChangesAsync.");
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        if (!acceptAllChangesOnSuccess)
            throw new NotSupportedException("Cần xác nhận thay đổi để ghi nhật ký.");
        var outer = Database.CurrentTransaction;
        Updates?.Capture(ChangeTracker.Entries(), outer?.TransactionId);
        var result = await SaveAuditedAsync(cancellationToken);
        if (outer == null && Updates != null) await Updates.PublishAsync();
        return result;
    }

    private async Task<int> SaveAuditedAsync(CancellationToken cancellationToken)
    {
        var pending = CaptureChanges();
        if (pending.Count == 0) return await base.SaveChangesAsync(true, cancellationToken);

        // Join the caller's transaction (including ParkingOperations), or own both writes.
        await using var transaction = Database.CurrentTransaction == null
            ? await Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            int changed = await base.SaveChangesAsync(true, cancellationToken);
            foreach (var item in pending)
            {
                var key = item.Entry.Metadata.FindPrimaryKey()!.Properties.Single().Name;
                item.Event.TargetId = Convert.ToInt64(item.Entry.Property(key).CurrentValue);
                if (item.Entry.Entity is ParkingLot lot) item.Event.ParkingLotId = lot.Id;
                AuditEvents.Add(item.Event);
            }
            await base.SaveChangesAsync(true, cancellationToken);
            if (transaction != null) await transaction.CommitAsync(cancellationToken);
            return changed;
        }
        catch
        {
            ChangeTracker.Clear();
            throw;
        }
    }
}
