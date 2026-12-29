using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using System.Text.RegularExpressions;

namespace SmartParking.Services;

public sealed class ParkingRule(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
    public static ParkingRule LotUnavailable(string message) => new(message, "LOT_UNAVAILABLE");
}

public class ParkingOperations(AppDbContext db, PricingService pricing, GuestAccess access)
{
    // Keep the check and the capacity write in the same short SQL transaction.
    // The lock also serializes requests from the same phone at different lots.
    public async Task<T> Write<T>(Func<Task<T>> action, System.Data.IsolationLevel isolation = System.Data.IsolationLevel.ReadCommitted)
    {
        await using var tx = await db.Database.BeginTransactionAsync(isolation);
        await CapacityHistory.LockAsync(db);
        var utc=DateTime.UtcNow;
        await db.Reservations.Where(r=>r.Status==Reservation.Held && r.ExpiresUtc<=utc)
            .ExecuteUpdateAsync(p=>p.SetProperty(r=>r.Status,Reservation.Expired)
                .SetProperty(r=>r.DepositStatus,r=>r.DepositStatus==Reservation.DepositHeld ? Reservation.DepositForfeited : r.DepositStatus)
                .SetProperty(r=>r.DepositResolvedUtc,r=>r.DepositStatus==Reservation.DepositHeld ? (DateTime?)utc : r.DepositResolvedUtc));
        var value=await action();
        var capacityChanges = CapacityHistory.ChangedLots(db);
        await db.SaveChangesAsync();
        await CapacityHistory.RecordAsync(db, capacityChanges);
        await tx.CommitAsync();
        if (db.Updates != null) await db.Updates.PublishAsync();
        return value;
    }

    public static string Plate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw new ParkingRule("Cần nhập biển số xe.");
        if (raw.Length > 30) throw new ParkingRule("Biển số quá dài.");
        var input = raw.Trim().Replace(" ", "");
        if (Regex.IsMatch(input, @"[^a-zA-Z0-9.-]"))
            throw new ParkingRule("Biển số có ký tự không hợp lệ.");
        var plate = input.Replace("-", "").Replace(".", "").ToUpperInvariant();
        if (!Regex.IsMatch(plate, @"^[0-9]{2}[A-Z]"))
            throw new ParkingRule("Biển phải bắt đầu bằng 2 chữ số và 1 chữ cái, ví dụ 37A.");
        if (!Regex.IsMatch(plate[3..], @"^[0-9]*\z"))
            throw new ParkingRule("Sau 1 chữ cái chỉ được nhập 5 chữ số.");
        if (plate.Length < 8) throw new ParkingRule($"Thiếu {8 - plate.Length} chữ số cuối.");
        if (plate.Length > 8) throw new ParkingRule($"Thừa {plate.Length - 8} chữ số cuối.");
        if (!Regex.IsMatch(input, @"^[0-9]{2}[A-Za-z]-?[0-9]{3}\.?[0-9]{2}\z"))
            throw new ParkingRule("Dấu phân cách sai vị trí. Nhập 37A12345 hoặc 37A-123.45.");
        return plate;
    }

    public static string CleanReason(string? reason, int min = 3, int max = 160)
    {
        var clean = reason?.Trim() ?? "";
        if (clean.Length < min || clean.Length > max)
            throw new ParkingRule($"Vui lòng nhập lý do từ {min} đến {max} ký tự.");
        return clean;
    }

    public record Confirmation(int? StaffId, string? OcrPlate, string? Reason, Guid? RequestId,
        int? Confidence, bool Verified = false, bool Automated = false);

    public static string? CorrectionReason(string confirmedPlate, string? ocrPlate, string? reason, bool verified)
    {
        if (string.IsNullOrWhiteSpace(ocrPlate) || Plate(confirmedPlate) == Plate(ocrPlate))
            return null;
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 140)
            throw new ParkingRule("Hãy ghi lại lý do sửa kết quả OCR, tối đa 140 ký tự.");
        if (!verified) throw new ParkingRule("Hãy xác minh xe tại cổng vì biển OCR khác biển lúc vào.");
        return reason.Trim();
    }

    private async Task RecordReading(ParkingSession session, Confirmation input, bool isExit)
    {
        var requestId = input.RequestId ?? Guid.NewGuid();
        if (requestId == Guid.Empty || await db.GateReadings.AnyAsync(r => r.RequestId == requestId))
            throw new ParkingRule("Yêu cầu đã xử lý hoặc không hợp lệ. Hãy kiểm tra lại lượt gửi.");
        var plate = session.LicensePlateNormalized;
        var read = string.IsNullOrWhiteSpace(input.OcrPlate) ? null : Plate(input.OcrPlate);
        if (input.Confidence is < 0 or > 100) throw new ParkingRule("Điểm OCR phải từ 0 đến 100.");
        db.GateReadings.Add(new GateReading {
            Session = session, IsExit = isExit, RequestId = requestId, StaffId = input.StaffId,
            RecordedUtc = DateTime.UtcNow, OcrPlate = read, ConfirmedPlate = plate,
            Confidence = read == null ? null : input.Confidence,
            Reason = input.Automated ? GateReading.AutomaticReason : CorrectionReason(plate, read, input.Reason, !isExit || input.Verified)
        });
    }

    public async Task<ParkingLot> Lot(int id) => await db.ParkingLots.WithCapacity().SingleOrDefaultAsync(p=>p.Id==id)
        ?? throw new ParkingRule("Không tìm thấy bãi.");

    public Task<Reservation> Reserve(int lotId,string plate,string phoneKey,Journey trip,int expectedMinutes,Guid requestId,string? revision=null,bool lastSpaceOnly=false,bool paidDeposit=false) => Write(async () =>
    {
        var lot=await Lot(lotId);
        var now=DateTime.UtcNow;
        var other=await db.Reservations.FirstOrDefaultAsync(r=>(r.Plate==plate || r.PhoneKey==phoneKey)
            && (r.Status==Reservation.Held || r.Status==Reservation.Arrived));
        if (other!=null)
        {
            if (other.PhoneKey==phoneKey && other.Plate==plate && other.ParkingLotId==lotId) return other;
            throw new ParkingRule("Số điện thoại hoặc xe đã có một suất. Hãy tìm lại mã trước khi đặt thêm.");
        }
        if (await db.ParkingSessions.AnyAsync(s=>s.LicensePlateNormalized==plate &&
            (s.Status==SessionStatuses.Parking || s.Status==SessionStatuses.Paid)))
            throw new ParkingRule("Xe đã có lượt gửi đang mở.");
        var state=Availability.For(lot,now);
        if (lot.Status!=ParkingLotStatuses.Approved)
            throw ParkingRule.LotUnavailable("Bãi đã tạm ngừng nhận xe.");
        if (!state.Verified || state.Free<1)
            throw ParkingRule.LotUnavailable(state.Verified ? "Bãi vừa hết chỗ." : "Bãi đang xác minh số chỗ.");
        if (lastSpaceOnly && state.Free != 1)
            throw new ParkingRule("Cần đúng một chỗ trống để diễn tập.");
        if (!Availability.Open(lot.OpenHours,DateTime.Now,paidDeposit ? Reservation.DepositHoldMinutes : trip.Minutes))
            throw ParkingRule.LotUnavailable("Bãi không còn nhận xe trong thời gian giữ chỗ.");
        LotTerms.RequireCurrent(lot, revision);
        if ((trip.Demo && !lot.DemoLocation) || trip.Lat!=lot.GateLatitude || trip.Lng!=lot.GateLongitude || trip.Minutes!=expectedMinutes ||
            trip.Minutes==0)
            throw new ParkingRule("Điều kiện giữ chỗ đã thay đổi. Hãy cập nhật lộ trình hoặc chọn bãi khác.");
        var hold=new Reservation{RequestId=requestId,ParkingLotId=lotId,PhoneKey=phoneKey,Plate=plate,
            CreatedUtc=now,ExpiresUtc=now.AddMinutes(paidDeposit ? Reservation.DepositHoldMinutes : trip.Minutes),TravelSeconds=trip.Seconds,
            DepositAmount=paidDeposit ? Reservation.FixedDeposit : 0m,
            DepositStatus=paidDeposit ? Reservation.DepositHeld : null,
            DepositPaidUtc=paidDeposit ? now : null,
            DistanceMeters=trip.Meters,IsDemo=trip.Demo || lot.DemoLocation};
        db.Reservations.Add(hold);
        return hold;
    });

    public Task<string> Arrival(int lotId,Guid code,bool release,string? reason=null,int? actorId=null) =>
        release ? ResolveHold(lotId,code,"RELEASE",string.IsNullOrWhiteSpace(reason)?"Nhân viên xác minh xe chưa vào bãi":reason,actorId)
        : Write(async () =>
    {
        var lot=await Lot(lotId);
        if (lot.Status!=ParkingLotStatuses.Approved) throw new ParkingRule("Bãi đang tạm khóa, ngừng ghi nhận xe mới đến cổng.");
        var hold=lot.Reservations.SingleOrDefault(r=>r.Code==code);
        var utc = DateTime.UtcNow;
        if (hold?.Status == Reservation.Held && !Availability.Open(lot.OpenHours, utc.ToLocalTime()))
            throw new ParkingRule("Ngoài giờ nhận xe.");
        if (hold==null || !hold.TryArrive(utc)) throw new ParkingRule("Mã không thuộc bãi hoặc không còn hiệu lực.");
        return "Đã ghi nhận xe đến. Kiểm tra biển số trước khi xác nhận vào.";
    });

    public Task<string> ResolveHold(int lotId, Guid code, string decision, string? reason, int? actorId) => Write(async () =>
    {
        var clean = CleanReason(reason, 3, 160);
        var utc = DateTime.UtcNow;
        var lot = await Lot(lotId);
        var hold = await db.Reservations.SingleOrDefaultAsync(r => r.ParkingLotId == lotId && r.Code == code)
            ?? throw new ParkingRule("Mã đặt không thuộc bãi này.");
        var inc = await db.Incidents.FirstOrDefaultAsync(i => i.ParkingLotId == lotId &&
            i.TargetType == "Reservation" && i.TargetId == hold.Id &&
            (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress));

        if (inc?.Resolution == IncidentResolutions.EscalateOwner)
            throw new ParkingRule("Suất đang chờ chủ bãi đối chiếu.");
        if (hold.Status == Reservation.Used)
            throw new ParkingRule("Suất đã chuyển thành lượt gửi, không thể hủy.");
        if (hold.Status == Reservation.Expired)
        {
            if (inc != null)
            {
                inc.Status = IncidentStatuses.Resolved;
                inc.ResolvedById = actorId;
                inc.Resolution = IncidentResolutions.ExpiredBeforeAction;
                inc.Conclusion = clean;
                inc.ResolvedUtc = inc.UpdatedUtc = utc;
            }
            return "Suất đã hết hạn trước khi xử lý; không hoàn thêm chỗ.";
        }
        if (hold.Status == Reservation.Cancelled)
        {
            if (inc != null)
            {
                inc.Status = IncidentStatuses.Resolved;
                inc.ResolvedById = actorId;
                inc.Resolution ??= IncidentResolutions.CancelHold;
                inc.Conclusion = clean;
                inc.ResolvedUtc = inc.UpdatedUtc = utc;
            }
            return "Suất đã được hủy trước đó; không thay đổi số chỗ.";
        }
        if (hold.Status == Reservation.Held)
        {
            if (decision != "CANCEL" || (lot.Status != ParkingLotStatuses.Suspended && Availability.For(lot, utc).Verified))
                throw new ParkingRule("Chỉ hủy suất đang giữ khi bãi tạm khóa hoặc cần đối chiếu sức chứa.");
            hold.Status = Reservation.Cancelled;
            hold.RefundDeposit(utc);
            hold.ResolutionReason = clean;
            hold.ResolvedById = actorId;
            hold.ResolvedUtc = utc;
            if (inc != null)
            {
                inc.Status = IncidentStatuses.Resolved;
                inc.ResolvedById = actorId;
                inc.Resolution = IncidentResolutions.CancelHold;
                inc.Conclusion = clean;
                inc.ResolvedUtc = inc.UpdatedUtc = utc;
            }
            return "Đã ghi nhận không tiếp nhận và hủy suất giữ.";
        }
        if (hold.Status == Reservation.Arrived)
        {
            if (decision == "ESCALATE")
            {
                if (inc == null)
                {
                    inc = new Incident
                    {
                        ParkingLotId = lotId,
                        Kind = IncidentKinds.ArrivedOverdue,
                        TargetType = "Reservation",
                        TargetId = hold.Id,
                        Summary = $"Biển {hold.Plate} · Suất đã đến cổng cần đối chiếu",
                        CreatedUtc = utc
                    };
                    db.Incidents.Add(inc);
                }
                inc.Status = IncidentStatuses.InProgress;
                inc.ClaimedById = actorId;
                inc.Resolution = IncidentResolutions.EscalateOwner;
                inc.Conclusion = clean;
                inc.UpdatedUtc = utc;
                return "Đã giữ nguyên suất và chuyển chủ bãi đối chiếu.";
            }
            if (decision == "RELEASE")
            {
                if (await db.ParkingSessions.AnyAsync(s => s.LicensePlateNormalized == hold.Plate &&
                    (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid)))
                    throw new ParkingRule("Xe đang có lượt gửi mở, không thể trả suất như xe chưa vào.");
                hold.Status = Reservation.Cancelled;
            hold.RefundDeposit(utc);
                hold.ResolutionReason = clean;
                hold.ResolvedById = actorId;
                hold.ResolvedUtc = utc;
                if (inc != null)
                {
                    inc.Status = IncidentStatuses.Resolved;
                    inc.ResolvedById = actorId;
                    inc.Resolution = IncidentResolutions.ConfirmNotEntered;
                    inc.Conclusion = clean;
                    inc.ResolvedUtc = inc.UpdatedUtc = utc;
                }
                return "Đã xác minh xe chưa vào, trả lại suất.";
            }
        }
        throw new ParkingRule("Thao tác xử lý suất không hợp lệ.");
    });

    public Task<ParkingLot> ChangeLotStatus(int lotId, string action, string? reason = null, Guid? simulationRun = null) => Write(async () =>
    {
        var utc = DateTime.UtcNow;
        var lot = await Lot(lotId);
        var state = Availability.For(lot, utc);

        if (simulationRun.HasValue)
        {
            var marker = $"Mô phỏng khóa bãi · {simulationRun:D}";
            if (!lot.DemoLocation || (action == "SUSPEND" && state.Held > 0) ||
                (action == "REOPEN" && lot.StatusReason != marker))
                throw new ParkingRule("Bãi đã thay đổi. Kiểm tra suất giữ và lý do khóa trước khi tiếp tục.");
            reason = marker;
        }
        switch (action)
        {
            case "APPROVE":
                if (lot.Status != ParkingLotStatuses.Pending)
                    throw new ParkingRule("Chỉ duyệt được hồ sơ đang ở trạng thái chờ duyệt (PENDING).");
                if (!state.Verified || state.Total < 1 || lot.GateLatitude == null || lot.GateLongitude == null)
                    throw new ParkingRule($"Không thể duyệt '{lot.Name}' vì chưa xác minh được vị trí cổng hoặc sức chứa.");
                Availability.NormalizeHours(lot.OpenHours);
                LotTerms.ValidatePrice(lot.PricePerUnit, lot.GraceMinutes, lot.UnitMinutes, lot.MaxDailyPrice, lot.ExitWindowMinutes);
                lot.Status = ParkingLotStatuses.Approved;
                lot.StatusReason = null;
                break;

            case "REJECT":
                if (lot.Status != ParkingLotStatuses.Pending)
                    throw new ParkingRule("Chỉ từ chối được hồ sơ đang ở trạng thái chờ duyệt (PENDING).");
                lot.Status = ParkingLotStatuses.Rejected;
                lot.StatusReason = CleanReason(reason, 3, 200);
                break;

            case "RESUBMIT":
                if (lot.Status != ParkingLotStatuses.Rejected)
                    throw new ParkingRule("Chỉ gửi duyệt lại được hồ sơ đã bị từ chối (REJECTED).");
                if (!state.Verified || state.Total < 1 || lot.GateLatitude == null || lot.GateLongitude == null)
                    throw new ParkingRule("Kiểm tra lại tọa độ cổng và sức chứa/sơ đồ trước khi gửi duyệt lại.");
                lot.Status = ParkingLotStatuses.Pending;
                lot.StatusReason = string.IsNullOrWhiteSpace(reason)
                    ? "Chủ bãi đã cập nhật hồ sơ và gửi duyệt lại"
                    : CleanReason(reason, 3, 200);
                break;

            case "SUSPEND":
                if (lot.Status != ParkingLotStatuses.Approved)
                    throw new ParkingRule("Chỉ tạm khóa được bãi đã duyệt đang hoạt động (APPROVED).");
                lot.Status = ParkingLotStatuses.Suspended;
                lot.StatusReason = string.IsNullOrWhiteSpace(reason)
                    ? "Tạm ngừng tiếp nhận khách mới"
                    : CleanReason(reason, 3, 200);

                var openTargets = await db.Incidents
                    .Where(i => i.ParkingLotId == lotId && i.TargetType == "Reservation" &&
                        (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress))
                    .Select(i => i.TargetId)
                    .ToListAsync();
                var tracked = openTargets.ToHashSet();
                foreach (var hold in lot.Reservations.Where(r => r.Active(utc)))
                {
                    if (hold.DepositStatus == Reservation.DepositHeld)
                    {
                        hold.RefundDeposit(utc);
                        if (hold.Status == Reservation.Held)
                        {
                            hold.Status = Reservation.Cancelled;
                            hold.ResolutionReason = "Bãi tạm đóng; hoàn toàn bộ cọc mô phỏng";
                            hold.ResolvedUtc = utc;
                            // Existing incidents remain traceable, but are no longer blocking.
                            continue;
                        }
                    }
                    if (tracked.Contains(hold.Id)) continue;
                    var kind = hold.Status == Reservation.Arrived ? IncidentKinds.ArrivedOverdue : IncidentKinds.HoldSuspended;
                    db.Incidents.Add(new Incident
                    {
                        ParkingLotId = lotId,
                        Kind = kind,
                        TargetType = "Reservation",
                        TargetId = hold.Id,
                        Status = IncidentStatuses.Open,
                        Summary = $"Biển {hold.Plate} · {(hold.Status == Reservation.Arrived ? "Đã đến cổng trước khi khóa bãi" : "Đang giữ suất khi tạm khóa bãi")}",
                        CreatedUtc = utc
                    });
                }
                break;

            case "REOPEN":
                if (lot.Status != ParkingLotStatuses.Suspended)
                    throw new ParkingRule("Chỉ mở lại được bãi đang tạm khóa (SUSPENDED).");
                // Close any HOLD_SUSPENDED incidents whose reservation already expired or completed before checking reopen blockers.
                var openHoldIncidents = await db.Incidents
                    .Where(i => i.ParkingLotId == lotId && i.TargetType == "Reservation" &&
                        (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress))
                    .ToListAsync();
                if (openHoldIncidents.Count > 0)
                {
                    var ids = openHoldIncidents.Select(i => i.TargetId).ToList();
                    var activeIds = (await db.Reservations
                        .Where(r => ids.Contains(r.Id) && (r.Status == Reservation.Arrived || (r.Status == Reservation.Held && r.ExpiresUtc > utc)))
                        .Select(r => r.Id)
                        .ToListAsync()).ToHashSet();
                    foreach (var staleInc in openHoldIncidents.Where(i => !activeIds.Contains(i.TargetId)))
                    {
                        staleInc.Status = IncidentStatuses.Resolved;
                        staleInc.Resolution = IncidentResolutions.ExpiredBeforeAction;
                        staleInc.Conclusion = "Suất giữ đã hết hiệu lực trước khi mở lại bãi";
                        staleInc.ResolvedUtc = staleInc.UpdatedUtc = utc;
                    }
                }
                var hasBlocking = openHoldIncidents.Any(i => i.Status != IncidentStatuses.Resolved) ||
                    await db.Incidents.AnyAsync(i => i.ParkingLotId == lotId && i.Kind == IncidentKinds.CapacityMismatch &&
                        (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress)) ||
                    lot.Reservations.Any(r => r.Status == Reservation.Arrived && r.ExpiresUtc <= utc);
                if (!state.Verified || state.Total < 1 || lot.GateLatitude == null || lot.GateLongitude == null || hasBlocking)
                    throw new ParkingRule("Cần xác minh tọa độ cổng, sức chứa và giải quyết hết suất giữ / sự cố treo trước khi mở lại bãi.");
                Availability.NormalizeHours(lot.OpenHours);
                LotTerms.ValidatePrice(lot.PricePerUnit, lot.GraceMinutes, lot.UnitMinutes, lot.MaxDailyPrice, lot.ExitWindowMinutes);
                lot.Status = ParkingLotStatuses.Approved;
                lot.StatusReason = null;
                break;

            default:
                throw new ParkingRule("Yêu cầu chuyển trạng thái bãi không hợp lệ.");
        }
        return lot;
    });

    public Task<Incident> ReportIncident(int lotId, string kind, string? summary, int actorId, string targetType = "ParkingLot", long? targetId = null) => Write(async () =>
    {
        if (kind is not (IncidentKinds.GateDispute or IncidentKinds.CapacityMismatch or IncidentKinds.StaleSession or IncidentKinds.ArrivedOverdue or IncidentKinds.HoldSuspended))
            throw new ParkingRule("Loại sự cố không hợp lệ.");
        var clean = CleanReason(summary, 5, 200);
        var actualTargetId = targetId ?? lotId;
        var existing = await db.Incidents.FirstOrDefaultAsync(i => i.ParkingLotId == lotId &&
            i.Kind == kind && i.TargetType == targetType && i.TargetId == actualTargetId &&
            (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress));
        if (existing != null)
            throw new ParkingRule($"Sự cố #{existing.Id} cùng đối tượng đang mở. Hãy xử lý sự cố hiện có.");
        var inc = new Incident
        {
            ParkingLotId = lotId,
            Kind = kind,
            TargetType = targetType,
            TargetId = actualTargetId,
            Status = IncidentStatuses.Open,
            Summary = clean,
            ClaimedById = actorId,
            CreatedUtc = DateTime.UtcNow
        };
        db.Incidents.Add(inc);
        return inc;
    });

    public Task<string> ResolveIncident(int lotId, long incidentId, Guid version, string resolution, string? conclusion, int actorId, bool asOwner = false) => Write(async () =>
    {
        var utc = DateTime.UtcNow;
        var clean = CleanReason(conclusion, 3, asOwner ? 160 : 200);
        var inc = await db.Incidents.SingleOrDefaultAsync(i => i.Id == incidentId && i.ParkingLotId == lotId)
            ?? throw new ParkingRule("Không tìm thấy sự cố tại bãi này.");
        if (inc.Status == IncidentStatuses.Resolved || inc.Version != version)
            throw new ParkingRule("Sự cố đã được xử lý hoặc cập nhật bởi người khác. Vui lòng tải lại.");

        var escalated = inc.Status == IncidentStatuses.InProgress &&
            inc.Resolution == IncidentResolutions.EscalateOwner;
        if (asOwner)
        {
            if (!escalated || inc.TargetType != "Reservation" || inc.Kind != IncidentKinds.ArrivedOverdue ||
                !await db.ParkingLots.AnyAsync(l => l.Id == lotId && l.OwnerId == actorId))
                throw new ParkingRule("Không có suất cần đối chiếu tại bãi của bạn.");
        }
        else if (escalated && inc.TargetType == "Reservation")
            throw new ParkingRule("Suất đang chờ chủ bãi đối chiếu.");

        if (resolution == IncidentResolutions.EscalateOwner)
        {
            if (inc.TargetType == "Reservation" && inc.Kind != IncidentKinds.ArrivedOverdue)
                throw new ParkingRule("Chỉ chuyển chủ bãi đối chiếu suất đã đến cổng.");
            if (escalated) throw new ParkingRule("Sự cố đã được chuyển chủ bãi đối chiếu.");
            inc.Status = IncidentStatuses.InProgress;
            inc.ClaimedById = actorId;
            inc.Resolution = IncidentResolutions.EscalateOwner;
            inc.Conclusion = clean;
            inc.UpdatedUtc = utc;
            return "Đã cập nhật và chuyển chủ bãi đối chiếu.";
        }

        var actualResolution = resolution;
        if (inc.TargetType == "Reservation")
        {
            var hold = await db.Reservations.SingleOrDefaultAsync(r => r.Id == inc.TargetId && r.ParkingLotId == lotId);
            if (hold == null) throw new ParkingRule("Không tìm thấy suất cần đối chiếu.");
            if (hold.Status == Reservation.Used)
            {
                if (!asOwner || resolution != IncidentResolutions.Reconciled || hold.SessionId == null)
                    throw new ParkingRule("Suất đã chuyển thành lượt gửi, không thể hủy.");
            }
            else
            {
                if (hold.Status == Reservation.Expired)
                {
                    actualResolution = IncidentResolutions.ExpiredBeforeAction;
                }
                else if (hold.Status == Reservation.Held)
                {
                    if (resolution != IncidentResolutions.CancelHold)
                        throw new ParkingRule("Chọn đúng kết luận cho suất đang giữ.");
                    hold.Status = Reservation.Cancelled;
            hold.RefundDeposit(utc);
                    hold.ResolutionReason = clean;
                    hold.ResolvedById = actorId;
                    hold.ResolvedUtc = utc;
                }
                else if (hold.Status == Reservation.Arrived && asOwner && resolution == IncidentResolutions.ConfirmEntered)
                {
                    await EnterCore(lotId, hold.Plate, hold.Code, null, $"Đối chiếu #{inc.Id}: {clean}", null, null, hold.Id);
                    hold.ResolutionReason = clean;
                    hold.ResolvedById = actorId;
                    hold.ResolvedUtc = utc;
                }
                else if (hold.Status == Reservation.Arrived)
                {
                    if (resolution != IncidentResolutions.ConfirmNotEntered)
                        throw new ParkingRule("Chọn đúng kết luận xác minh xe chưa vào cho suất đã đến.");
                    if (await db.ParkingSessions.AnyAsync(s => s.LicensePlateNormalized == hold.Plate &&
                        (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid)))
                        throw new ParkingRule("Xe đang có lượt gửi mở, không thể giải phóng suất như xe chưa vào.");
                    hold.Status = Reservation.Cancelled;
            hold.RefundDeposit(utc);
                    hold.ResolutionReason = clean;
                    hold.ResolvedById = actorId;
                    hold.ResolvedUtc = utc;
                }
            }
        }
        else if (inc.TargetType == "ParkingSession" && inc.Kind == IncidentKinds.StaleSession)
        {
            if (resolution != IncidentResolutions.VerifiedStillParked)
                throw new ParkingRule("Không tự đóng lượt quá giờ; hãy xác nhận xe vẫn đỗ hoặc chuyển chủ bãi.");
            var s = await db.ParkingSessions.SingleOrDefaultAsync(x => x.Id == inc.TargetId && x.ParkingLotId == lotId);
            if (s != null && (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
            {
                var tag = $"Đã kiểm tra #{inc.Id}: {clean}";
                var merged = string.IsNullOrWhiteSpace(s.Note) ? tag : $"{s.Note} | {tag}";
                s.Note = merged.Length <= 500 ? merged : merged[..500];
                s.UpdatedAt = DateTime.Now;
            }
        }

        inc.Status = IncidentStatuses.Resolved;
        inc.ResolvedById = actorId;
        inc.Resolution = actualResolution;
        inc.Conclusion = clean;
        inc.ResolvedUtc = inc.UpdatedUtc = utc;
        return "Đã lưu kết luận sự cố.";
    });

    public Task<ParkingSession> Enter(int lotId,string raw,Guid? code,Confirmation confirmation,string? image=null,string? phone=null,byte[]? photo=null,Guid? simulationRun=null) =>
        Write(async () => {
            var session = await EnterCore(lotId, raw, code, image, null, phone, photo, null, simulationRun);
            await RecordReading(session, confirmation, false);
            return session;
        });

    // The caller owns the capacity lock and transaction, including incident resolution.
    private async Task<ParkingSession> EnterCore(int lotId, string raw, Guid? code, string? image,
        string? note, string? phone, byte[]? photo, long? reconciledHoldId, Guid? simulationRun = null)
    {
        var lot=await Lot(lotId);
        var plate=Plate(raw);
        var utc=DateTime.UtcNow;
        var hold=lot.Reservations.SingleOrDefault(r=>r.Plate==plate && r.Active(utc));
        if (simulationRun.HasValue)
        {
            if (!lot.DemoLocation || (hold != null && (code != hold.Code || !hold.IsDemo)))
                throw new ParkingRule("Cần bãi mẫu và biển mô phỏng chưa giữ suất.");
            note = $"Mô phỏng cổng · {simulationRun:D}";
        }
        if (reconciledHoldId.HasValue)
        {
            if (hold?.Id != reconciledHoldId || hold?.Status != Reservation.Arrived ||
                !Availability.CanAdmit(lot, null, utc))
                throw new ParkingRule("Chỉ ghi nhận xe sau đối chiếu khi bãi đang mở nhận và suất vẫn ở cổng.");
        }
        else if (hold != null && await db.Incidents.AnyAsync(i => i.ParkingLotId == lotId &&
            i.TargetType == "Reservation" && i.TargetId == hold.Id && i.Status != IncidentStatuses.Resolved))
            throw new ParkingRule("Suất có sự cố chưa giải quyết. Hãy hoàn tất đối chiếu trước khi nhận xe.");
        else if (!Availability.CanAdmit(lot, hold, utc))
            throw new ParkingRule(hold?.Status == Reservation.Arrived && hold.ExpiresUtc <= utc
                ? "Đã quá hạn đối chiếu. Nhân viên cần xử lý suất đã đến trước khi nhận xe."
                : "Bãi chưa mở nhận xe.");
        if(code.HasValue && (hold==null || hold.Code!=code))
            throw new ParkingRule("Mã đặt không còn hiệu lực, sai bãi hoặc chưa khớp biển số.");
        if(hold==null && await db.Reservations.AnyAsync(r=>r.Plate==plate && (r.Status==Reservation.Arrived || (r.Status==Reservation.Held && r.ExpiresUtc>utc))))
            throw new ParkingRule("Xe đang giữ suất tại bãi khác. Vui lòng kiểm tra lại.");
        if(await db.ParkingSessions.AnyAsync(s=>s.LicensePlateNormalized==plate && (s.Status==SessionStatuses.Parking || s.Status==SessionStatuses.Paid)))
            throw new ParkingRule("Xe đã có lượt gửi đang mở.");
        var state=Availability.For(lot,utc);
        if(!state.Verified || (state.Free<1 && hold==null)) throw new ParkingRule("Hết suất hoặc cần đối chiếu sức chứa.");
        // For lots with in-lot AI camera monitoring, gate check-in reserves capacity without auto-assigning a slot.
        var slot = (lot.UsesMap && lot.AiSlotMonitoringEnabled) ? null : state.Candidates.FirstOrDefault();
        // Resolve only after admission succeeds, inside the cross-lot capacity lock.
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(v => v.Plate == plate)
            ?? new Vehicle { Plate = plate };
        var supplied = string.IsNullOrWhiteSpace(phone) ? null : access.Key(GuestAccess.Phone(phone.Trim()));
        if (hold != null && supplied != null && supplied != hold.PhoneKey)
            throw new ParkingRule("Xe đã đặt chỗ. Để trống SĐT để dùng số đã xác minh khi đặt.");
        var session=new ParkingSession{ParkingLotId=lotId,Vehicle=vehicle,PhoneKey=hold?.PhoneKey ?? supplied,
            LicensePlateNormalized=plate,CheckInAt=DateTime.Now,SlotId=slot?.Id,EntryImageUrl=image,Note=note,
            PricingVersion=PricingService.CurrentVersion,AppliedPricePerUnit=lot.PricePerUnit,
            AppliedUnitMinutes=lot.UnitMinutes,AppliedGraceMinutes=lot.GraceMinutes,
            AppliedMaxDailyPrice=lot.MaxDailyPrice,AppliedExitWindowMinutes=lot.ExitWindowMinutes};
        db.ParkingSessions.Add(session);
        if (photo != null) db.GatePhotos.Add(new GatePhoto { Session = session, Jpeg = photo });
        if(hold!=null)
        {
            hold.Status=Reservation.Used;
            hold.ArrivedUtc??=utc;
            hold.Session=session;
            if (hold.DepositStatus == Reservation.DepositHeld)
            {
                // A short/low-price stay must not be overcharged. Refund any excess over
                // the first chargeable unit immediately, credit the rest exactly once.
                var minimumFee = pricing.CalculateD01Fee(session.CheckInAt, session.CheckInAt.AddTicks(1),
                    lot.PricePerUnit, lot.UnitMinutes, lot.GraceMinutes, lot.MaxDailyPrice);
                var credit = hold.ApplyDeposit(minimumFee, utc);
                if (credit > 0)
                {
                    session.AmountPaid += credit;
                    db.PaymentTransactions.Add(new PaymentTransaction
                    {
                        Session = session, PaymentRef = "DEP-" + hold.RequestId.ToString("N"),
                        Method = "DEPOSIT", IsSimulated = true, Amount = credit,
                        Status = PaymentStatuses.Completed, CreatedAt = (hold.DepositPaidUtc ?? utc).ToLocalTime(),
                        PaidAt = session.CheckInAt
                    });
                }
            }
        }
        return session;
    }

    public Task<decimal> Collect(int lotId,long sessionId,int actor,decimal expected,string method) => Write(async () =>
    {
        if (method is not ("CASH" or "TRANSFER")) throw new ParkingRule("Chọn phương thức thanh toán.");
        var s = await db.ParkingSessions.Include(x=>x.ParkingLot).Include(x=>x.Transactions)
            .SingleOrDefaultAsync(x=>x.Id==sessionId && x.ParkingLotId==lotId &&
                (x.Status==SessionStatuses.Parking || x.Status==SessionStatuses.Paid))
            ?? throw new ParkingRule("Không tìm thấy lượt tại bãi này.");
        var now = DateTime.Now;
        var due = pricing.IsWithinExitWindow(s,s.ParkingLot!,now) ? 0 : pricing.CalculateRemainingDue(s,s.ParkingLot!,now);
        if (due<=0 || expected!=due) throw new ParkingRule("Khoản thu đã thay đổi hoặc đã thanh toán. Hãy kiểm tra lại.");
        foreach(var tx in s.Transactions.Where(t=>t.Status==PaymentStatuses.Pending)) tx.Status=PaymentStatuses.Failed;
        db.PaymentTransactions.Add(new PaymentTransaction {
            Session=s,SessionId=s.Id,PaymentRef="GATE-"+Guid.NewGuid().ToString("N"),Method=method,IsSimulated=true,
            Amount=due,Status=PaymentStatuses.Completed,CollectedById=actor,CreatedAt=now,PaidAt=now
        });
        s.AmountPaid+=due;
        s.AmountDue=0;
        s.PaidAt=s.UpdatedAt=now;
        s.Status=SessionStatuses.Paid;
        s.QuotedAmount=null;
        s.QuoteExpiresAt=null;
        return due;
    });

    public Task<ParkingSession> Exit(int lotId,string raw,Confirmation confirmation,string? image=null,long? inspectedId=null) =>
        Write(() => ExitCore(lotId,raw,confirmation,image,inspectedId));

    private async Task<ParkingSession> ExitCore(int lotId,string raw,Confirmation confirmation,string? image=null,long? inspectedId=null)
    {
        var plate=Plate(raw);
        var s=await db.ParkingSessions.Include(x=>x.ParkingLot).SingleOrDefaultAsync(x=>x.ParkingLotId==lotId &&
            x.LicensePlateNormalized==plate && (x.Status==SessionStatuses.Parking || x.Status==SessionStatuses.Paid))
            ?? throw new ParkingRule("Không tìm thấy xe đang gửi tại bãi này.");
        var now=DateTime.Now;
        if(inspectedId.HasValue && inspectedId!=s.Id) throw new ParkingRule("Lượt gửi đã thay đổi. Vui lòng kiểm tra lại.");
        var due=pricing.IsWithinExitWindow(s,s.ParkingLot!,now) ? 0 : pricing.CalculateRemainingDue(s,s.ParkingLot!,now);
        if(due>0) throw new ParkingRule($"Chưa thể ra. Cần thanh toán {due:N0}đ tại cổng hoặc trên web.");
        await db.GatePhotos.Where(p=>p.SessionId==s.Id).ExecuteDeleteAsync();
        var staleIncs = await db.Incidents.Where(i => i.ParkingLotId == lotId && i.TargetType == "ParkingSession" &&
            i.TargetId == s.Id && (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress)).ToListAsync();
        var exitUtc = DateTime.UtcNow;
        foreach (var inc in staleIncs)
        {
            inc.Status = IncidentStatuses.Resolved;
            inc.Resolution = IncidentResolutions.Reconciled;
            inc.Conclusion = "Xe đã hoàn tất thanh toán và ra cổng hợp lệ";
            inc.ResolvedUtc = inc.UpdatedUtc = exitUtc;
        }
        s.Status=SessionStatuses.Completed;
        s.AmountDue=0;
        await RecordReading(s, confirmation, true);
        s.ExitImageUrl=image;
        s.CheckOutAt=s.UpdatedAt=now;
        s.SlotId=null;
        s.NeedsReview=false;
        return s;
    }

    public record AutoGateResult(string Decision, string Plate, long SessionId, decimal Due, bool Booked, bool BarrierOpen, string Message);

    // This authorizes and records simulated passage only, never sends a hardware command.
    // OCR confidence and agreement are checked server-side before entry; lock protects last-space and duplicate events.
    public Task<AutoGateResult> AutomaticGate(int lotId,int actorId,int deviceId,string raw,int confidence,Guid requestId,string? phone=null) => Write<AutoGateResult>(async () =>
    {
        var plate=Plate(raw);
        if (confidence<85 || confidence>100 || requestId==Guid.Empty) throw new ParkingRule("Nhận diện chưa đủ tin cậy. Đối chiếu thủ công.");
        if (!await db.Users.AnyAsync(u=>u.Id==actorId&&u.IsActive&&u.Role==UserRoles.Staff&&u.ParkingLotId==lotId))
            throw new ParkingRule("Phân công bãi không còn hiệu lực.");
        var camera=await db.ParkingDevices.Include(d=>d.Gate).SingleOrDefaultAsync(d=>d.Id==deviceId&&d.ParkingLotId==lotId&&d.DeviceType==DeviceTypes.CameraAnpr);
        if (camera?.Gate==null || camera.Status!=DeviceStatuses.Online || camera.Gate.Direction is not ("IN" or "OUT"))
            throw new ParkingRule("Camera cổng không hợp lệ hoặc đang ngoại tuyến.");
        var isExit=camera.Gate.Direction=="OUT";
        var prior=await db.GateReadings.Include(r=>r.Session).SingleOrDefaultAsync(r=>r.RequestId==requestId);
        if (prior!=null)
        {
            if (prior.Session.ParkingLotId!=lotId || prior.ConfirmedPlate!=plate || prior.IsExit!=isExit)
                throw new ParkingRule("Yêu cầu đã được dùng cho xe hoặc cổng khác.");
            return new("REPLAY",plate,prior.SessionId,0,false,false,"Yêu cầu đã xử lý. Không mở barie lần nữa.");
        }
        var lot=await Lot(lotId);
        if(lot.UsesMap||lot.AiSlotMonitoringEnabled) throw new ParkingRule("Bãi chưa chuyển sang chế độ quản lý lượt.");
        var confirm=new Confirmation(actorId,plate,null,requestId,confidence,true,true);
        if (!isExit)
        {
            var booked=lot.Reservations.Any(r=>r.Plate==plate&&r.Active(DateTime.UtcNow));
            var entered=await EnterCore(lotId,plate,null,null,"Cổng IN tự động (mô phỏng)",phone,null,null);
            await RecordReading(entered,confirm,false);
            // Session ID is assigned when Write saves below; use vehicle code and plate in UI.
            await db.SaveChangesAsync();
            return new("ENTERED",plate,entered.Id,0,booked,true,booked?"Đã nhận xe đặt trước.":"Đã nhận xe vãng lai.");
        }
        var session=lot.Sessions.SingleOrDefault(s=>s.LicensePlateNormalized==plate)
            ?? throw new ParkingRule("Không tìm thấy lượt gửi đang hoạt động ở bãi này.");
        var now=DateTime.Now;
        var due=pricing.IsWithinExitWindow(session,lot,now)?0:pricing.CalculateRemainingDue(session,lot,now);
        if (due>0)
        {
            // Existing five-minute quote window prevents fee drift during payment. Expired quotes are recalculated.
            if (!(session.QuoteExpiresAt>now && session.QuotedAmount.HasValue))
            {
                session.QuotedAmount=due;
                session.QuoteExpiresAt=now.AddMinutes(5);
                session.AmountDue=due;
            }
            return new("PAYMENT_REQUIRED",plate,session.Id,due,false,false,"Chưa thanh toán đủ. Barie đóng; thanh toán rồi quét lại cổng ra.");
        }
        var exited=await ExitCore(lotId,plate,confirm,inspectedId:session.Id);
        return new("EXITED",plate,exited.Id,0,false,true,"Đã xác nhận xe qua cổng ra mô phỏng, trả lại suất.");
    });

    public Task<(ServiceRenewal Renewal, bool Replayed)> RenewServicePlan(RenewalQuote quote) => Write(async () =>
    {
        var lot = await db.ParkingLots.SingleOrDefaultAsync(p => p.Id == quote.LotId && p.OwnerId == quote.OwnerId)
            ?? throw new ParkingRule("Không tìm thấy bãi thuộc quyền sở hữu.");

        // A completed receipt survives quote expiry and later changes to the catalog.
        var replay = await db.ServiceRenewals.SingleOrDefaultAsync(r => r.RequestId == quote.RequestId);
        if (replay != null)
        {
            if (replay.Source != RenewalSources.DemoRenewal || replay.ParkingLotId != lot.Id ||
                replay.ActorId != quote.OwnerId || replay.PackageId != quote.PackageId ||
                replay.Periods != quote.Periods || replay.UnitPrice != quote.Price ||
                replay.PreviousExpiresAt != quote.PreviousExpiry || replay.NewExpiresAt != quote.NewExpiry)
                throw new ParkingRule("Mã yêu cầu đã dùng cho nội dung khác.");
            return (replay, true);
        }

        var pkg = await db.ServicePackages.SingleOrDefaultAsync(sp => sp.PackageId == quote.PackageId)
            ?? throw new ParkingRule("Gói không còn tồn tại. Vui lòng chọn lại.");
        var now = PlanExpiry.Now;
        quote.ValidateCurrent(lot, pkg, now);
        lot.ServicePackageId = pkg.PackageId;
        lot.ServicePlanName = pkg.PackageName;
        lot.ServicePlanExpiresAt = quote.NewExpiry;

        var renewal = new ServiceRenewal
        {
            RequestId = quote.RequestId,
            ParkingLotId = lot.Id,
            PackageId = pkg.PackageId,
            PackageName = pkg.PackageName,
            UnitPrice = pkg.Price,
            Periods = quote.Periods,
            Amount = pkg.Price * quote.Periods,
            PreviousExpiresAt = quote.PreviousExpiry,
            NewExpiresAt = quote.NewExpiry,
            Source = RenewalSources.DemoRenewal,
            IsSimulated = true,
            ActorId = quote.OwnerId,
            ActorRole = UserRoles.Owner,
            Reason = "Gia hạn mô phỏng · " + PricingService.PeriodLabel(pkg.DurationDays, quote.Periods),
            CreatedAt = now
        };
        db.ServiceRenewals.Add(renewal);
        return (renewal, false);
    }, System.Data.IsolationLevel.Serializable);

    public Task<ServiceRenewal> AdjustServicePlan(
        int lotId, int adminId, int? packageId, int addMonths, DateTime? customExpiryDate, bool expireNow, string? reason) => Write(async () =>
    {
        var cleanReason = CleanReason(reason, 3, 200);
        var lot = await db.ParkingLots.Include(p => p.ServicePackage).FirstOrDefaultAsync(p => p.Id == lotId)
            ?? throw new ParkingRule("Không tìm thấy bãi đỗ.");

        ServicePackage? pkg = null;
        if (packageId is > 0)
        {
            pkg = await db.ServicePackages.FindAsync(packageId.Value)
                ?? throw new ParkingRule("Không tìm thấy gói dịch vụ được chọn.");
            lot.ServicePackageId = pkg.PackageId;
            lot.ServicePlanName = pkg.PackageName;
        }
        else
        {
            pkg = lot.ServicePackage;
        }

        var now = PlanExpiry.Now;
        var prevExpiry = lot.ServicePlanExpiresAt;
        DateTime newExpiry = prevExpiry;
        int periods = 0;

        if (expireNow)
        {
            newExpiry = now.AddDays(-1);
        }
        else if (customExpiryDate.HasValue)
        {
            newExpiry = customExpiryDate.Value.Date.AddHours(23).AddMinutes(59);
        }
        else if (addMonths > 0)
        {
            periods = addMonths;
            newExpiry = PricingService.CalculateRenewedExpiry(prevExpiry, now, pkg?.DurationDays ?? 30, periods);
        }

        lot.ServicePlanExpiresAt = newExpiry;

        var adjustment = new ServiceRenewal
        {
            RequestId = Guid.NewGuid(),
            ParkingLotId = lot.Id,
            PackageId = lot.ServicePackageId,
            PackageName = lot.ServicePlanName,
            UnitPrice = 0m,
            Periods = periods,
            Amount = 0m,
            PreviousExpiresAt = prevExpiry,
            NewExpiresAt = newExpiry,
            Source = RenewalSources.AdminAdjust,
            IsSimulated = true,
            ActorId = adminId,
            ActorRole = UserRoles.Admin,
            Reason = cleanReason,
            CreatedAt = now
        };
        db.ServiceRenewals.Add(adjustment);
        return adjustment;
    });
}
