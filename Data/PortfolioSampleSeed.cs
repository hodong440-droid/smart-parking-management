using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Data;

public sealed record PortfolioSeedSummary(
    bool Applied,
    string DatabaseName,
    int LotsAdded,
    int SlotsAdded,
    int CamerasAdded,
    int RoisAdded,
    int OpenSessionsAdded,
    int CompletedSessionsAdded,
    int PaymentsAdded,
    int ReservationsAdded,
    IReadOnlyList<string> Notes);

/// <summary>
/// Opt-in, idempotent portfolio sample data seeder for SmartParking (3 existing lots + 2 new outdoor single-level Vinh lots).
/// Hard-guarded by: Development environment, canonical .\SQLEXPRESS instance, explicit --expected-db match,
/// and strict database allowlist (exact "SmartParking_Local" OR disposable "SmartParking_Test_P23_*").
/// Rejects SmartParking_Dev, SmartParkingDB, SmartParking_Demo, Production, and conflicting flags.
/// </summary>
public static class PortfolioSampleSeed
{
    public const string Marker = "[DEMO-PORTFOLIO]";
    public const string SeedSlotSource = "SEED_DEMO";
    private static readonly Regex TestDbRegex = new(@"^SmartParking_Test_P23_[A-Za-z0-9_]+$", RegexOptions.Compiled);

    private sealed record NewOutdoorLotSpec(
        string Key,
        string Name,
        string Address,
        double Lat,
        double Lng,
        decimal PricePerUnit,
        decimal MaxDailyPrice,
        int Rows,
        int Cols,
        string[] Zones,
        int SlotsPerZone,
        string GatePrefix);

    private static readonly NewOutdoorLotSpec[] NewOutdoorLots =
    [
        new(
            "CHOVINH",
            "Bãi đỗ xe Chợ Vinh",
            "Khu vực Chợ Vinh, TP. Vinh, Nghệ An (dữ liệu minh họa)",
            18.6656, 105.6768,
            20000m, 120000m,
            5, 5, ["A", "B", "C"], 4, "CV"),
        new(
            "DHVINH",
            "Bãi đỗ xe Đại học Vinh",
            "Khu vực Đại học Vinh, TP. Vinh, Nghệ An (dữ liệu minh họa)",
            18.6598, 105.6957,
            15000m, 100000m,
            5, 4, ["A", "B", "C"], 3, "DHV")
    ];

    private static readonly HashSet<string> AllowedExistingLotNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bãi đỗ ô tô Trung Tâm TP. Vinh",
        "Bãi đỗ ô tô Vincom Vinh",
        "Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh",
        "Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh (Demo CAD)"
    };

    public static Guid DeterministicGuid(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("SP-PORTFOLIO:" + key));
        return new Guid(hash[..16]);
    }

    public static bool IsAllowedTargetDatabase(string dbName, out string reason)
    {
        if (string.IsNullOrWhiteSpace(dbName))
        {
            reason = "Tên database trống.";
            return false;
        }
        if (string.Equals(dbName, "SmartParking_Local", StringComparison.OrdinalIgnoreCase) ||
            TestDbRegex.IsMatch(dbName))
        {
            reason = "OK";
            return true;
        }
        reason = $"Database '{dbName}' không nằm trong allowlist (chỉ chấp nhận exact 'SmartParking_Local' hoặc 'SmartParking_Test_P23_*').";
        return false;
    }

    public static async Task<PortfolioSeedSummary> RunAsync(
        AppDbContext db,
        GuestAccess guestAccess,
        bool isDevelopment,
        bool apply,
        string? expectedDb)
    {
        if (!isDevelopment)
            throw new InvalidOperationException("Seed chỉ được phép chạy trong môi trường Development.");

        var conn = db.Database.GetDbConnection();
        var dbName = conn.Database;
        var dataSource = conn.DataSource?.Trim() ?? "";

        if (!IsAllowedTargetDatabase(dbName, out var allowReason))
            throw new InvalidOperationException(allowReason);

        if (apply)
        {
            if (string.IsNullOrWhiteSpace(expectedDb) || !string.Equals(expectedDb.Trim(), dbName, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Chế độ --seed-portfolio-apply bắt buộc truyền --expected-db={dbName} khớp chính xác tên database hiệu lực.");
        }

        // Verify canonical SQL Server instance .\SQLEXPRESS before any query/write
        var instanceName = "";
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT ISNULL(CAST(SERVERPROPERTY('InstanceName') AS NVARCHAR(128)), '');";
            instanceName = Convert.ToString(await cmd.ExecuteScalarAsync())?.Trim() ?? "";
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        var isCanonicalSqlExpress = string.Equals(instanceName, "SQLEXPRESS", StringComparison.OrdinalIgnoreCase);
        if (!isCanonicalSqlExpress)
        {
            throw new InvalidOperationException(
                $"Từ chối seed: SQL Server instance '{dataSource}' (InstanceName='{instanceName}') không phải canonical .\\SQLEXPRESS.");
        }

        // Verify schema matches migrations before querying new columns
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            throw new InvalidOperationException(
                $"Database '{dbName}' còn {pending.Count} migration chưa áp dụng ({string.Join(", ", pending)}). Không chạy seed trước khi backup & migrate.");
        }

        var notes = new List<string>();
        int lotsAdded = 0, slotsAdded = 0, camerasAdded = 0, roisAdded = 0;
        int openAdded = 0, completedAdded = 0, paymentsAdded = 0, holdsAdded = 0;

        await using var tx = apply ? await db.Database.BeginTransactionAsync() : null;
        if (apply)
            await CapacityHistory.LockAsync(db);

        var defaultOwner = await db.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(u => u.Role == UserRoles.Owner)
            ?? throw new InvalidOperationException("Chưa có tài khoản OWNER nào trong database.");
        var defaultPackage = await db.ServicePackages.OrderBy(p => p.PackageId).FirstOrDefaultAsync();
        var staffByLot = await db.Users
            .Where(u => u.Role == UserRoles.Staff && u.IsActive && u.ParkingLotId.HasValue)
            .OrderBy(u => u.Id)
            .GroupBy(u => u.ParkingLotId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.First().Id);

        var nowLocal = DateTime.Now;
        var nowUtc = DateTime.UtcNow;

        // 1. Add 2 new outdoor single-level Vinh lots (idempotent by exact Name)
        foreach (var spec in NewOutdoorLots)
        {
            var existingLot = await db.ParkingLots
                .Include(l => l.MapCells)
                .Include(l => l.Devices).ThenInclude(d => d.Gate)
                .FirstOrDefaultAsync(l => l.Name == spec.Name || l.Name == (spec.Key == "CHOVINH" ? "Bãi minh họa Chợ Vinh (Ngoài trời)" : "Bãi minh họa Đại học Vinh (Ngoài trời)"));

            if (existingLot == null)
            {
                int slotCount = spec.Zones.Length * spec.SlotsPerZone;
                lotsAdded++;
                slotsAdded += slotCount;
                camerasAdded += 3;
                roisAdded += slotCount;
                notes.Add($"[MỚI] {spec.Name} ({slotCount} ô A/B/C, 3 camera, {slotCount} ROI minh họa)");

                if (!apply)
                {
                    // Mirror apply counts accurately in preview dry-run (3 open, 6 completed, 2 holds per new lot)
                    int previewOpen = Math.Min(3, Math.Max(0, slotCount - 2));
                    int previewHolds = Math.Min(2, Math.Max(0, slotCount - previewOpen));
                    openAdded += previewOpen;
                    completedAdded += 6;
                    paymentsAdded += 6;
                    holdsAdded += previewHolds;
                    notes.Add($"  (Dự kiến cho {spec.Name}): +{previewOpen} mở, +6 hoàn tất, +{previewHolds} giữ trước (tổng free ban đầu={slotCount}).");
                    continue;
                }

                existingLot = new ParkingLot
                {
                    Name = spec.Name,
                    Address = spec.Address,
                    OpenHours = "05:30 - 23:30",
                    UsesMap = true,
                    OutdoorSingleLevel = true,
                    AiSlotMonitoringEnabled = true,
                    MapRows = spec.Rows,
                    MapCols = spec.Cols,
                    Capacity = null,
                    PricePerUnit = spec.PricePerUnit,
                    UnitMinutes = 60,
                    GraceMinutes = 0,
                    MaxDailyPrice = spec.MaxDailyPrice,
                    ExitWindowMinutes = 15,
                    GateLatitude = spec.Lat,
                    GateLongitude = spec.Lng,
                    DemoLocation = true,
                    Status = ParkingLotStatuses.Approved,
                    OwnerId = defaultOwner.Id,
                    ServicePackageId = defaultPackage?.PackageId,
                    ServicePlanName = defaultPackage?.PackageName ?? "Standard",
                    ServicePlanExpiresAt = nowLocal.AddDays(90),
                    CreatedAt = nowLocal
                };
                db.ParkingLots.Add(existingLot);
                await db.SaveChangesAsync();

                // Horizontal aisles so 100% of slots are reachable by Availability.Reachable
                var slotCells = new List<ParkingMapCell>();
                for (int c = 0; c <= spec.SlotsPerZone; c++)
                {
                    db.ParkingMapCells.Add(new ParkingMapCell
                    {
                        ParkingLotId = existingLot.Id, Floor = 1, Row = 0, Col = c,
                        CellType = c == 0 ? MapCellTypes.Entrance : MapCellTypes.Road,
                        Zone = "A", Status = SlotStatuses.Available
                    });
                    db.ParkingMapCells.Add(new ParkingMapCell
                    {
                        ParkingLotId = existingLot.Id, Floor = 1, Row = 3, Col = c,
                        CellType = MapCellTypes.Road,
                        Zone = "B", Status = SlotStatuses.Available
                    });
                }
                foreach (var spineRow in new[] { 1, 2, 4 })
                {
                    db.ParkingMapCells.Add(new ParkingMapCell
                    {
                        ParkingLotId = existingLot.Id, Floor = 1, Row = spineRow, Col = 0,
                        CellType = MapCellTypes.Road,
                        Zone = spineRow == 1 ? "A" : spineRow == 2 ? "B" : "C",
                        Status = SlotStatuses.Available
                    });
                }
                var zoneRows = new[] { (Zone: spec.Zones[0], Row: 1), (Zone: spec.Zones[1], Row: 2), (Zone: spec.Zones[2], Row: 4) };
                foreach (var zr in zoneRows)
                {
                    for (int c = 1; c <= spec.SlotsPerZone; c++)
                    {
                        var cell = new ParkingMapCell
                        {
                            ParkingLotId = existingLot.Id, Floor = 1, Row = zr.Row, Col = c,
                            CellType = MapCellTypes.Slot, SlotCode = $"{zr.Zone}{c:00}",
                            Zone = zr.Zone, Status = SlotStatuses.Available
                        };
                        db.ParkingMapCells.Add(cell);
                        slotCells.Add(cell);
                    }
                }

                var camIn = new ParkingDevice
                {
                    ParkingLotId = existingLot.Id, Name = $"Camera cổng vào {spec.GatePrefix}",
                    DeviceType = DeviceTypes.CameraAnpr, Status = DeviceStatuses.Online, LastCheckedAt = nowLocal,
                    Gate = new GateCamera { GateCode = $"{spec.GatePrefix}-IN", Direction = "IN" }
                };
                var camOut = new ParkingDevice
                {
                    ParkingLotId = existingLot.Id, Name = $"Camera cổng ra {spec.GatePrefix}",
                    DeviceType = DeviceTypes.CameraAnpr, Status = DeviceStatuses.Online, LastCheckedAt = nowLocal,
                    Gate = new GateCamera { GateCode = $"{spec.GatePrefix}-OUT", Direction = "OUT" }
                };
                var camLot = new ParkingDevice
                {
                    ParkingLotId = existingLot.Id, Name = $"Camera giám sát ô AI {spec.GatePrefix}",
                    DeviceType = DeviceTypes.CameraAnpr, Status = DeviceStatuses.Online, LastCheckedAt = nowLocal
                };
                db.ParkingDevices.AddRange(camIn, camOut, camLot);
                await db.SaveChangesAsync();

                // Illustrative normalized ROI grid (must be recalibrated to real camera mounting angle)
                double cellW = 1.0 / spec.SlotsPerZone;
                double cellH = 1.0 / spec.Zones.Length;
                foreach (var cell in slotCells)
                {
                    int rIdx = cell.Row == 1 ? 0 : cell.Row == 2 ? 1 : 2;
                    int cIdx = cell.Col - 1;
                    db.SlotCameraRois.Add(new SlotCameraRoi
                    {
                        ParkingLotId = existingLot.Id, DeviceId = camLot.Id, SlotId = cell.Id,
                        X = Math.Round(cIdx * cellW + 0.01, 4),
                        Y = Math.Round(rIdx * cellH + 0.01, 4),
                        Width = Math.Round(cellW - 0.02, 4),
                        Height = Math.Round(cellH - 0.02, 4),
                        IsActive = true
                    });
                }
                await db.SaveChangesAsync();
            }
            else
            {
                notes.Add($"[GIỮ NGUYÊN] {spec.Name} đã tồn tại (Id={existingLot.Id}).");
            }
        }

        // 2. Restrict seeding strictly to the 3 approved existing lots + 2 new outdoor lots
        var allowedNames = new HashSet<string>(AllowedExistingLotNames, StringComparer.OrdinalIgnoreCase);
        foreach (var spec in NewOutdoorLots) allowedNames.Add(spec.Name);

        var targetLots = await db.ParkingLots
            .Include(l => l.MapCells)
            .Include(l => l.Sessions)
            .Include(l => l.Reservations)
            .Where(l => allowedNames.Contains(l.Name))
            .OrderBy(l => l.Id)
            .ToListAsync();

        var pricing = new PricingService();

        foreach (var lot in targetLots)
        {
            if (lot.Status != ParkingLotStatuses.Approved)
            {
                notes.Add($"[BỎ QUA] Bãi #{lot.Id} ({lot.Name}) đang ở trạng thái {lot.Status}.");
                continue;
            }

            var state = Availability.For(lot, nowUtc);
            if (!state.Verified)
            {
                notes.Add($"[BỎ QUA] Bãi #{lot.Id} ({lot.Name}) sức chứa chưa xác minh (mismatch).");
                continue;
            }

            var freeSlots = state.Candidates.OrderBy(c => c.SlotCode).ToList();
            int? lotStaffId = staffByLot.TryGetValue(lot.Id, out var sid) ? sid : null;
            int lotOpenAdded = 0, lotDoneAdded = 0, lotHoldAdded = 0;

            // Completed sessions — keyed by exact Note marker so re-run never duplicates even after exits
            for (int i = 1; i <= 6; i++)
            {
                var exactNote = $"{Marker}|LOT={lot.Id}|COMPLETED={i}";
                if (await db.ParkingSessions.AnyAsync(s => s.ParkingLotId == lot.Id && s.Note == exactNote))
                    continue;

                var plate = MakeSyntheticPlate(lot.Id, 1, i);
                if (await HasNonSeedSessionAsync(db, plate))
                {
                    notes.Add($"[SKIP COLLISION] Biển tổng hợp {i} trùng dữ liệu thật, bỏ qua.");
                    continue;
                }

                lotDoneAdded++;
                completedAdded++;
                paymentsAdded++;
                if (!apply) continue;

                var vehicle = await GetOrCreateVehicleAsync(db, plate);
                var checkIn = nowLocal.AddHours(-(2 + i * 3)).AddMinutes(-15);
                var checkOut = checkIn.AddMinutes(95 + (i % 3) * 30);
                var fee = pricing.CalculateTotalFee(checkIn, checkOut, lot);
                var paymentRef = $"PF-L{lot.Id}-C{i}";

                var s = new ParkingSession
                {
                    ParkingLotId = lot.Id,
                    VehicleId = vehicle.Id,
                    LicensePlateNormalized = plate,
                    Status = SessionStatuses.Completed,
                    CheckInAt = checkIn,
                    CheckOutAt = checkOut,
                    PaidAt = checkOut.AddMinutes(-5),
                    AmountDue = 0,
                    AmountPaid = fee,
                    PricingVersion = PricingService.CurrentVersion,
                    AppliedPricePerUnit = lot.PricePerUnit,
                    AppliedUnitMinutes = lot.UnitMinutes,
                    AppliedGraceMinutes = lot.GraceMinutes,
                    AppliedMaxDailyPrice = lot.MaxDailyPrice,
                    AppliedExitWindowMinutes = lot.ExitWindowMinutes,
                    Note = exactNote,
                    CreatedAt = checkIn,
                    UpdatedAt = checkOut
                };
                db.ParkingSessions.Add(s);
                await db.SaveChangesAsync();

                if (!await db.PaymentTransactions.AnyAsync(t => t.PaymentRef == paymentRef))
                {
                    db.PaymentTransactions.Add(new PaymentTransaction
                    {
                        SessionId = s.Id,
                        PaymentRef = paymentRef,
                        Method = i % 2 == 0 ? "TRANSFER" : "CASH",
                        IsSimulated = true,
                        Amount = fee,
                        Status = PaymentStatuses.Completed,
                        CollectedById = lotStaffId,
                        CreatedAt = checkOut.AddMinutes(-5),
                        PaidAt = checkOut.AddMinutes(-5)
                    });
                }
            }

            // Open sessions — keyed by exact Note marker (even if later checked out, re-run stays +0)
            int maxOpen = Math.Max(0, state.Free - 2);
            for (int i = 1; i <= 3 && lotOpenAdded < maxOpen; i++)
            {
                var exactNote = $"{Marker}|LOT={lot.Id}|OPEN={i}";
                if (await db.ParkingSessions.AnyAsync(s => s.ParkingLotId == lot.Id && s.Note == exactNote))
                    continue;

                var plate = MakeSyntheticPlate(lot.Id, 2, i);
                if (await HasNonSeedSessionAsync(db, plate))
                {
                    notes.Add($"[SKIP COLLISION] Biển mở tổng hợp {i} trùng dữ liệu thật, bỏ qua.");
                    continue;
                }

                lotOpenAdded++;
                openAdded++;
                if (!apply) continue;

                var vehicle = await GetOrCreateVehicleAsync(db, plate);
                bool leaveSearching = lot.UsesMap && lot.AiSlotMonitoringEnabled && i == 3;
                ParkingMapCell? chosenSlot = null;
                if (lot.UsesMap && !leaveSearching && freeSlots.Count > 0)
                {
                    chosenSlot = freeSlots[0];
                    freeSlots.RemoveAt(0);
                }

                var checkIn = nowLocal.AddMinutes(-(20 + i * 18));
                db.ParkingSessions.Add(new ParkingSession
                {
                    ParkingLotId = lot.Id,
                    VehicleId = vehicle.Id,
                    LicensePlateNormalized = plate,
                    SlotId = chosenSlot?.Id,
                    SlotSource = chosenSlot != null ? SeedSlotSource : null,
                    SlotObservedUtc = chosenSlot != null ? nowUtc.AddMinutes(-5) : null,
                    Status = SessionStatuses.Parking,
                    CheckInAt = checkIn,
                    AmountDue = 0,
                    AmountPaid = 0,
                    PricingVersion = PricingService.CurrentVersion,
                    AppliedPricePerUnit = lot.PricePerUnit,
                    AppliedUnitMinutes = lot.UnitMinutes,
                    AppliedGraceMinutes = lot.GraceMinutes,
                    AppliedMaxDailyPrice = lot.MaxDailyPrice,
                    AppliedExitWindowMinutes = lot.ExitWindowMinutes,
                    Note = exactNote,
                    CreatedAt = checkIn,
                    UpdatedAt = checkIn
                });
            }

            // Upcoming reservations using project's HMACSHA256 GuestAccess.Key (never plain SHA256)
            int maxHolds = Math.Max(0, state.Free - lotOpenAdded);
            for (int i = 1; i <= 2 && lotHoldAdded < maxHolds; i++)
            {
                var reqId = DeterministicGuid($"HOLD-{lot.Id}-{i}");
                if (await db.Reservations.AnyAsync(r => r.RequestId == reqId))
                    continue;

                var plate = MakeSyntheticPlate(lot.Id, 3, i);
                if (await HasNonSeedSessionAsync(db, plate))
                {
                    notes.Add($"[SKIP COLLISION] Biển đặt trước tổng hợp {i} trùng dữ liệu thật, bỏ qua.");
                    continue;
                }

                lotHoldAdded++;
                holdsAdded++;
                if (!apply) continue;

                var syntheticPhone = $"090000{lot.Id:00}{i:00}";
                var phoneKey = guestAccess.Key(GuestAccess.Phone(syntheticPhone));
                db.Reservations.Add(new Reservation
                {
                    ParkingLotId = lot.Id,
                    Code = DeterministicGuid($"CODE-{lot.Id}-{i}"),
                    RequestId = reqId,
                    Plate = plate,
                    PhoneKey = phoneKey,
                    DistanceMeters = 1200 + i * 300,
                    TravelSeconds = 240 + i * 60,
                    IsDemo = true,
                    CreatedUtc = nowUtc,
                    ExpiresUtc = nowUtc.AddMinutes(15),
                    Status = Reservation.Held
                });
            }

            notes.Add($"Bãi #{lot.Id} ({lot.Name}): +{lotOpenAdded} mở, +{lotDoneAdded} hoàn tất, +{lotHoldAdded} giữ trước (free trước seed={state.Free}).");
        }

        if (apply)
        {
            await db.SaveChangesAsync();
            await tx!.CommitAsync();
        }

        return new PortfolioSeedSummary(
            apply, dbName, lotsAdded, slotsAdded, camerasAdded, roisAdded,
            openAdded, completedAdded, paymentsAdded, holdsAdded, notes);
    }

    private static Task<bool> HasNonSeedSessionAsync(AppDbContext db, string plate)
        => db.ParkingSessions.AnyAsync(s =>
            s.LicensePlateNormalized == plate &&
            (s.Note == null || !s.Note.StartsWith(Marker + "|")));

    private static string MakeSyntheticPlate(int lotId, int group, int index)
    {
        var code = (lotId % 10) * 10000 + group * 100 + index;
        return $"37P{code:00000}";
    }

    private static async Task<Vehicle> GetOrCreateVehicleAsync(AppDbContext db, string plate)
    {
        var v = await db.Vehicles.SingleOrDefaultAsync(x => x.Plate == plate);
        if (v != null) return v;
        v = new Vehicle { Plate = plate };
        db.Vehicles.Add(v);
        await db.SaveChangesAsync();
        return v;
    }
}
