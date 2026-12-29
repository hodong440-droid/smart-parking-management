using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed record SlotObservationInput(
    long SlotId,
    string SlotCode,
    string AiStatus,
    string? PlateRaw,
    double Confidence,
    int StableFrames,
    string? Note = null);

public sealed record SlotObservationOutcome(
    bool Assigned,
    string Status,
    string Message,
    long? SessionId,
    string? SlotCode,
    string? PlateNormalized,
    long ObservationId);

public sealed class SlotMonitoringService(AppDbContext db, ParkingOperations ops)
{
    public const double DefaultMinConfidence = 0.55;
    /// <summary>Hard server floor: clients cannot lower this below 3 trailing consecutive frames.</summary>
    public const int DefaultMinStableFrames = 3;

    public static Guid ComputeDeterministicEventId(int lotId, int deviceId, long slotId, string batchHash)
    {
        var input = Encoding.UTF8.GetBytes($"D08:{lotId}:{deviceId}:{slotId}:{batchHash}");
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input, hash);
        return new Guid(hash[..16]);
    }

    public Task<SlotObservationOutcome> ConfirmObservationAsync(
        int lotId,
        int deviceId,
        long slotId,
        Guid eventId,
        string? plateRaw,
        double confidence,
        int stableFrames,
        DateTime observedUtc,
        string? note = null,
        double minConfidence = DefaultMinConfidence,
        int minStableFrames = DefaultMinStableFrames,
        string aiStatus = "stable") => ops.Write(async () =>
    {
        var requiredFrames = Math.Max(DefaultMinStableFrames, minStableFrames);
        var requiredConf = Math.Max(DefaultMinConfidence, minConfidence);
        return await ConfirmCoreAsync(
            lotId, deviceId, slotId, eventId, aiStatus, plateRaw, confidence, stableFrames,
            observedUtc, note, requiredConf, requiredFrames, blockedDuplicatePlate: false);
    });

    /// <summary>
    /// Atomically processes a multi-ROI batch from one camera inside the shared capacity lock.
    /// Flags any plate that appears `stable` across 2+ ROIs in the same batch as PENDING_REVIEW
    /// instead of assigning them sequentially.
    /// </summary>
    public Task<List<SlotObservationOutcome>> ConfirmBatchAsync(
        int lotId,
        int deviceId,
        string batchHash,
        DateTime capturedUtc,
        IReadOnlyList<SlotObservationInput> items,
        string? sourceNote = null,
        double minConfidence = DefaultMinConfidence) => ops.Write(async () =>
    {
        var requiredConf = Math.Max(DefaultMinConfidence, minConfidence);
        var requiredFrames = DefaultMinStableFrames;

        // Detect cross-ROI duplicate plates BEFORE assigning any slot
        var stablePlateCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (!string.Equals(item.AiStatus, "stable", StringComparison.OrdinalIgnoreCase))
                continue;
            var norm = TryNormalizePlate(item.PlateRaw);
            if (norm == null) continue;
            stablePlateCounts[norm] = stablePlateCounts.GetValueOrDefault(norm) + 1;
        }

        var outcomes = new List<SlotObservationOutcome>(items.Count);
        foreach (var item in items)
        {
            if (string.Equals(item.AiStatus, "empty", StringComparison.OrdinalIgnoreCase))
                continue;

            var norm = TryNormalizePlate(item.PlateRaw);
            var isCrossRoiDup = norm != null && stablePlateCounts.GetValueOrDefault(norm) >= 2;
            var eventId = ComputeDeterministicEventId(lotId, deviceId, item.SlotId, batchHash);
            var mergedNote = AppendNote(sourceNote, item.Note);

            var outcome = await ConfirmCoreAsync(
                lotId,
                deviceId,
                item.SlotId,
                eventId,
                item.AiStatus,
                item.PlateRaw,
                item.Confidence,
                item.StableFrames,
                capturedUtc,
                mergedNote,
                requiredConf,
                requiredFrames,
                isCrossRoiDup);
            outcomes.Add(outcome);
        }

        return outcomes;
    });

    private async Task<SlotObservationOutcome> ConfirmCoreAsync(
        int lotId,
        int deviceId,
        long slotId,
        Guid eventId,
        string aiStatus,
        string? plateRaw,
        double confidence,
        int stableFrames,
        DateTime observedUtc,
        string? note,
        double minConfidence,
        int minStableFrames,
        bool blockedDuplicatePlate)
    {
        if (eventId == Guid.Empty)
            throw new ParkingRule("Mã sự kiện camera (EventId) không hợp lệ.");

        var lot = await db.ParkingLots
            .Include(l => l.MapCells)
            .Include(l => l.Devices)
            .Include(l => l.Sessions.Where(s => s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
            .Include(l => l.Reservations.Where(r => r.Status == Reservation.Held || r.Status == Reservation.Arrived))
            .SingleOrDefaultAsync(l => l.Id == lotId)
            ?? throw new ParkingRule("Không tìm thấy bãi đỗ.");

        if (!lot.UsesMap || !lot.AiSlotMonitoringEnabled)
            throw new ParkingRule("Bãi đỗ chưa bật chế độ giám sát ô bằng camera AI.");

        var camera = lot.Devices.SingleOrDefault(d => d.Id == deviceId);
        if (camera == null || camera.DeviceType != DeviceTypes.CameraAnpr || camera.Status != DeviceStatuses.Online)
            throw new ParkingRule("Camera không thuộc bãi đỗ, không phải camera AI hoặc đang ngoại tuyến.");

        var slot = lot.MapCells.SingleOrDefault(c => c.Id == slotId && c.CellType == MapCellTypes.Slot);
        if (slot == null)
            throw new ParkingRule("Ô đỗ không thuộc bãi đỗ đã chọn.");

        var roiExists = await db.SlotCameraRois.AsNoTracking().AnyAsync(r =>
            r.ParkingLotId == lotId && r.DeviceId == deviceId && r.SlotId == slotId && r.IsActive);
        if (!roiExists)
            throw new ParkingRule("Camera chưa được cấu hình vùng ROI cho ô đỗ này.");

        var normalizedUtc = observedUtc.Kind == DateTimeKind.Utc
            ? observedUtc
            : DateTime.SpecifyKind(observedUtc, DateTimeKind.Utc);

        // Idempotency check by deterministic EventId
        var existing = await db.SlotObservations.AsNoTracking()
            .SingleOrDefaultAsync(o => o.EventId == eventId);
        if (existing != null)
        {
            return new SlotObservationOutcome(
                false,
                SlotObservationStatuses.IgnoredDuplicate,
                "Sự kiện đã được xử lý trước đó (bỏ qua trùng lặp).",
                existing.SessionId,
                slot.SlotCode,
                existing.PlateNormalized,
                existing.Id);
        }

        var cleanNote = TrimNote(note);
        var plate = TryNormalizePlate(plateRaw);

        // Hard gate: AI status MUST be exactly "stable"
        if (!string.Equals(aiStatus, "stable", StringComparison.OrdinalIgnoreCase))
        {
            var reason = $"Trạng thái AI '{aiStatus}' chưa đủ điều kiện tự gán.";
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview, AppendNote(cleanNote, reason));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, reason + " Đã chuyển chờ xác minh.",
                null, slot.SlotCode, plate, obs.Id);
        }

        // Cross-ROI duplicate protection
        if (blockedDuplicatePlate)
        {
            var reason = $"Biển {plate} xuất hiện ổn định ở nhiều vùng ROI cùng lúc — cần nhân viên đối chiếu.";
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview, AppendNote(cleanNote, reason));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, reason, null, slot.SlotCode, plate, obs.Id);
        }

        if (plate == null)
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, null, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview,
                AppendNote(cleanNote, "Không đọc rõ biển số hợp lệ."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, "Chưa đọc rõ biển số — chuyển chờ xác minh.",
                null, slot.SlotCode, null, obs.Id);
        }

        if (stableFrames < minStableFrames || confidence < minConfidence)
        {
            var reason = stableFrames < minStableFrames
                ? $"Xe chưa ổn định ({stableFrames}/{minStableFrames} khung hình)."
                : $"Độ tin cậy thấp ({confidence:P0} < {minConfidence:P0}).";
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview, AppendNote(cleanNote, reason));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, reason + " Đã chuyển chờ xác minh.",
                null, slot.SlotCode, plate, obs.Id);
        }

        // Reachability & maintenance check
        var reachableIds = Availability.Reachable(lot).Select(c => c.Id).ToHashSet();
        if (!reachableIds.Contains(slot.Id))
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview,
                AppendNote(cleanNote, $"Ô {slot.SlotCode} ngoài tuyến (không có đường từ cổng)."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, $"Ô {slot.SlotCode} ngoài tuyến — không thể tự gán.",
                null, slot.SlotCode, plate, obs.Id);
        }

        if (slot.Status == SlotStatuses.Maintenance)
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview,
                AppendNote(cleanNote, $"Ô {slot.SlotCode} đang bảo trì."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status, $"Ô {slot.SlotCode} đang bảo trì — chuyển chờ xác minh.",
                null, slot.SlotCode, plate, obs.Id);
        }

        // Match active session in this lot (PARKING or PAID)
        var session = await db.ParkingSessions.SingleOrDefaultAsync(s =>
            s.ParkingLotId == lotId &&
            s.LicensePlateNormalized == plate &&
            (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));

        if (session == null)
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, null, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.PendingReview,
                AppendNote(cleanNote, $"Không có lượt gửi đang mở cho biển {plate}."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status,
                $"Không tìm thấy lượt đang gửi của {plate} tại bãi — chuyển chờ xác minh.",
                null, slot.SlotCode, plate, obs.Id);
        }

        // Reject observations older than check-in time
        var checkInUtc = DateTime.SpecifyKind(session.CheckInAt, DateTimeKind.Local).ToUniversalTime();
        if (normalizedUtc < checkInUtc.AddSeconds(-5))
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.IgnoredStale,
                AppendNote(cleanNote, "Thời điểm ghi nhận cũ hơn giờ xe vào cổng."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status,
                "Sự kiện cũ hơn giờ xe vào cổng — đã bỏ qua.",
                session.Id, slot.SlotCode, plate, obs.Id);
        }

        // Stale event protection: older observations must never overwrite newer assignments
        if (session.SlotObservedUtc.HasValue && normalizedUtc <= session.SlotObservedUtc.Value)
        {
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.IgnoredStale,
                AppendNote(cleanNote, "Dữ liệu cũ hơn vị trí hiện tại đã ghi nhận."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status,
                "Sự kiện cũ hơn lần xác nhận gần nhất — đã bỏ qua.",
                session.Id, slot.SlotCode, plate, obs.Id);
        }

        // Reject independent occupied flag without matching active session
        var occupant = await db.ParkingSessions.AsNoTracking().SingleOrDefaultAsync(s =>
            s.SlotId == slotId &&
            s.Id != session.Id &&
            (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));

        if (occupant != null)
        {
            session.NeedsReview = true;
            session.UpdatedAt = DateTime.Now;
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.IgnoredConflict,
                AppendNote(cleanNote, $"Xung đột ô {slot.SlotCode}: đang có lượt #{occupant.Id} ({occupant.LicensePlateNormalized})."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status,
                $"Xung đột tại ô {slot.SlotCode}: đang gắn cho {occupant.LicensePlateNormalized} — cần nhân viên đối chiếu.",
                session.Id, slot.SlotCode, plate, obs.Id);
        }

        if (slot.Status == SlotStatuses.Occupied && session.SlotId != slotId)
        {
            session.NeedsReview = true;
            session.UpdatedAt = DateTime.Now;
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.IgnoredConflict,
                AppendNote(cleanNote, $"Ô {slot.SlotCode} đang báo bận độc lập chưa gắn lượt."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(false, obs.Status,
                $"Ô {slot.SlotCode} đang báo bận độc lập — chuyển nhân viên đối chiếu.",
                session.Id, slot.SlotCode, plate, obs.Id);
        }

        // Confirm existing slot idempotently
        if (session.SlotId == slotId)
        {
            session.SlotObservedUtc = normalizedUtc;
            session.SlotSource = SlotSources.CameraAi;
            session.SlotConfidence = confidence;
            session.SlotCameraId = deviceId;
            session.UpdatedAt = DateTime.Now;
            var obs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
                normalizedUtc, SlotObservationStatuses.Confirmed,
                AppendNote(cleanNote, $"Xác nhận lại xe đang đỗ tại {slot.SlotCode}."));
            db.SlotObservations.Add(obs);
            await db.SaveChangesAsync();
            return new SlotObservationOutcome(true, obs.Status,
                $"Đã xác nhận xe {plate} vẫn ở ô {slot.SlotCode}.",
                session.Id, slot.SlotCode, plate, obs.Id);
        }

        // Assign (or move) slot cleanly; inside count stays identical so Availability.For never double-counts.
        var previousSlotCode = session.SlotId.HasValue
            ? lot.MapCells.FirstOrDefault(c => c.Id == session.SlotId.Value)?.SlotCode
            : null;
        session.SlotId = slotId;
        session.SlotObservedUtc = normalizedUtc;
        session.SlotSource = SlotSources.CameraAi;
        session.SlotConfidence = confidence;
        session.SlotCameraId = deviceId;
        session.NeedsReview = false;
        session.UpdatedAt = DateTime.Now;

        var moveNote = previousSlotCode != null
            ? $"Chuyển từ {previousSlotCode} sang {slot.SlotCode}."
            : $"Gán lần đầu vào ô {slot.SlotCode}.";
        var confirmedObs = CreateObservation(eventId, lotId, deviceId, slotId, session.Id, plate, confidence, stableFrames,
            normalizedUtc, SlotObservationStatuses.Confirmed, AppendNote(cleanNote, moveNote));
        db.SlotObservations.Add(confirmedObs);
        await db.SaveChangesAsync();

        return new SlotObservationOutcome(true, confirmedObs.Status,
            previousSlotCode != null
                ? $"Đã chuyển xe {plate} từ {previousSlotCode} sang ô {slot.SlotCode}."
                : $"Đã tự động gán xe {plate} vào ô {slot.SlotCode}.",
            session.Id, slot.SlotCode, plate, confirmedObs.Id);
    }

    /// <summary>
    /// Staff manual override/resolution for a pending or conflicted slot observation with mandatory audit reason.
    /// Enforces reachability, maintenance, occupied-conflict, and lot ownership invariants.
    /// </summary>
    public Task<SlotObservationOutcome> ResolveObservationAsync(
        int lotId,
        long observationId,
        int actorId,
        string action,
        long? targetSlotId,
        long? sessionId,
        string? reason) => ops.Write(async () =>
    {
        var cleanReason = ParkingOperations.CleanReason(reason, 3, 200);
        var lot = await db.ParkingLots
            .Include(l => l.MapCells)
            .Include(l => l.Sessions.Where(s => s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid))
            .Include(l => l.Reservations.Where(r => r.Status == Reservation.Held || r.Status == Reservation.Arrived))
            .SingleOrDefaultAsync(l => l.Id == lotId)
            ?? throw new ParkingRule("Không tìm thấy bãi đỗ.");

        if (!lot.UsesMap || !lot.AiSlotMonitoringEnabled)
            throw new ParkingRule("Giám sát ô đã ngừng sử dụng; lịch sử giữ nguyên.");
        var obs = await db.SlotObservations
            .SingleOrDefaultAsync(o => o.Id == observationId && o.ParkingLotId == lotId)
            ?? throw new ParkingRule("Không tìm thấy sự kiện nhận diện ô tại bãi này.");

        if (obs.Status is not (SlotObservationStatuses.PendingReview or SlotObservationStatuses.IgnoredConflict))
            throw new ParkingRule("Sự kiện này đã được xử lý trước đó.");

        if (string.Equals(action, "REJECT", StringComparison.OrdinalIgnoreCase))
        {
            obs.Status = SlotObservationStatuses.Rejected;
            obs.Note = TrimNote($"Từ chối bởi NV#{actorId}: {cleanReason}");
            return new SlotObservationOutcome(false, obs.Status, "Đã từ chối sự kiện chờ xác minh.",
                obs.SessionId, null, obs.PlateNormalized, obs.Id);
        }

        if (!string.Equals(action, "ASSIGN", StringComparison.OrdinalIgnoreCase))
            throw new ParkingRule("Hành động xử lý không hợp lệ.");

        var resolvedSlotId = targetSlotId ?? obs.SlotId;
        var slot = lot.MapCells.SingleOrDefault(c => c.Id == resolvedSlotId && c.CellType == MapCellTypes.Slot)
            ?? throw new ParkingRule("Ô đỗ không hợp lệ hoặc không thuộc bãi này.");

        var reachableIds = Availability.Reachable(lot).Select(c => c.Id).ToHashSet();
        if (!reachableIds.Contains(slot.Id))
            throw new ParkingRule($"Ô {slot.SlotCode} ngoài tuyến (không có đường từ cổng), không thể gán.");

        if (slot.Status == SlotStatuses.Maintenance)
            throw new ParkingRule($"Ô {slot.SlotCode} đang bảo trì, không thể gán.");

        ParkingSession? session = null;
        if (sessionId.HasValue)
        {
            session = await db.ParkingSessions.SingleOrDefaultAsync(s =>
                s.Id == sessionId.Value && s.ParkingLotId == lotId &&
                (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));
        }
        else if (obs.SessionId.HasValue)
        {
            session = await db.ParkingSessions.SingleOrDefaultAsync(s =>
                s.Id == obs.SessionId.Value && s.ParkingLotId == lotId &&
                (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));
        }
        else if (!string.IsNullOrEmpty(obs.PlateNormalized))
        {
            session = await db.ParkingSessions.SingleOrDefaultAsync(s =>
                s.LicensePlateNormalized == obs.PlateNormalized && s.ParkingLotId == lotId &&
                (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));
        }

        if (session == null)
            throw new ParkingRule("Không tìm thấy lượt xe đang mở phù hợp để gán ô.");

        var conflict = await db.ParkingSessions.AsNoTracking().AnyAsync(s =>
            s.SlotId == resolvedSlotId && s.Id != session.Id &&
            (s.Status == SessionStatuses.Parking || s.Status == SessionStatuses.Paid));
        if (conflict)
            throw new ParkingRule($"Ô {slot.SlotCode} đang có xe khác chiếm chỗ.");

        if (slot.Status == SlotStatuses.Occupied && session.SlotId != resolvedSlotId)
            throw new ParkingRule($"Ô {slot.SlotCode} đang báo bận độc lập, không thể ghi đè.");

        session.SlotId = resolvedSlotId;
        session.SlotObservedUtc = DateTime.UtcNow;
        session.SlotSource = SlotSources.StaffManual;
        session.SlotConfidence = obs.Confidence;
        session.SlotCameraId = obs.DeviceId;
        session.NeedsReview = false;
        session.UpdatedAt = DateTime.Now;

        obs.SessionId = session.Id;
        obs.SlotId = resolvedSlotId;
        obs.PlateNormalized = session.LicensePlateNormalized;
        obs.Status = SlotObservationStatuses.Confirmed;
        obs.Note = TrimNote($"NV#{actorId} xác minh gán {slot.SlotCode}: {cleanReason}");

        return new SlotObservationOutcome(true, obs.Status,
            $"Đã xác minh gán xe {session.LicensePlateNormalized} vào ô {slot.SlotCode}.",
            session.Id, slot.SlotCode, session.LicensePlateNormalized, obs.Id);
    });

    private static string? TryNormalizePlate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try { return ParkingOperations.Plate(raw); }
        catch (ParkingRule) { return null; }
    }

    private static SlotObservation CreateObservation(
        Guid eventId, int lotId, int deviceId, long slotId, long? sessionId,
        string? plate, double confidence, int stableFrames, DateTime observedUtc,
        string status, string? note) => new()
    {
        EventId = eventId,
        ParkingLotId = lotId,
        DeviceId = deviceId,
        SlotId = slotId,
        SessionId = sessionId,
        PlateNormalized = plate,
        Confidence = Math.Clamp(confidence, 0.0, 1.0),
        StableFrames = Math.Max(0, stableFrames),
        ObservedUtc = observedUtc,
        Status = status,
        Note = TrimNote(note),
        CreatedUtc = DateTime.UtcNow
    };

    private static string? TrimNote(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var clean = value.Trim();
        return clean.Length <= 250 ? clean : clean[..250];
    }

    private static string AppendNote(string? baseNote, string? suffix)
    {
        if (string.IsNullOrWhiteSpace(suffix)) return baseNote ?? "";
        return string.IsNullOrWhiteSpace(baseNote) ? suffix : $"{baseNote} | {suffix}";
    }
}
