using Microsoft.EntityFrameworkCore;
using SmartParking.Helpers;
using SmartParking.Models;

namespace SmartParking.Data;

public static class DbInitializer
{
    public static void Initialize(AppDbContext context, bool balanced = false, bool exceptions = false)
    {
        if (context.Users.Any() || context.ParkingLots.Any()) return;
        var adminPassword = Environment.GetEnvironmentVariable("SMARTPARKING_SEED_ADMIN");
        if (!PasswordHelper.IsValidNew(adminPassword))
            throw new InvalidOperationException("Thiết lập SMARTPARKING_SEED_ADMIN từ 8 đến 128 ký tự trước khi tạo dữ liệu mẫu.");
        SeedBaseData(context, adminPassword!, balanced);
        SeedCadDemoLot(context);
        SeedStandardLotMap(context, context.ParkingLots.Single(p => p.Name == "Bãi đỗ ô tô Vincom Vinh"));

        if (exceptions)
        {
            var then = DateTime.Now.AddDays(-4);
            context.ParkingSessions.Add(new ParkingSession
            {
                ParkingLotId = context.ParkingLots.Single(p => !p.UsesMap).Id,
                Vehicle = new Vehicle { Plate = "37A46001" },
                LicensePlateNormalized = "37A46001",
                Status = SessionStatuses.Expired,
                CheckInAt = then, CreatedAt = then,
                Note = "Ngoại lệ mẫu · lượt cũ hết hạn chưa có giờ ra, cần đối chiếu"
            });
            context.SaveChanges();
        }
        if (balanced)
        {
            // Only the newly generated map cells are normalized here.
            foreach (var cell in context.ParkingMapCells.Local.Where(c => c.Status == SlotStatuses.Occupied))
                cell.Status = SlotStatuses.Available;
            context.SaveChanges();
        }

        if (!context.ParkingDevices.Any())
        {
            var allLots = context.ParkingLots.OrderBy(l => l.Id).ToList();
            var devices = new List<ParkingDevice>();
            foreach (var lot in allLots)
            {
                devices.AddRange(new[]
                {
                    new ParkingDevice
                    {
                        ParkingLotId = lot.Id,
                        Name = "Camera ANPR Cổng Vào",
                        DeviceType = DeviceTypes.CameraAnpr,
                        Location = "Cổng VÀO",
                        Status = DeviceStatuses.Online,
                        Gate = new GateCamera { GateCode = $"VINH-{lot.Id:00}-IN", Direction = "IN" }
                    },
                    new ParkingDevice
                    {
                        ParkingLotId = lot.Id,
                        Name = "Camera ANPR Cổng Ra",
                        DeviceType = DeviceTypes.CameraAnpr,
                        Location = "Cổng RA",
                        Status = DeviceStatuses.Online,
                        Gate = new GateCamera { GateCode = $"VINH-{lot.Id:00}-OUT", Direction = "OUT" }
                    },
                    new ParkingDevice { ParkingLotId = lot.Id, Name = "Thanh Barie Tự Động 01", DeviceType = DeviceTypes.Barrier, Location = "Cổng VÀO", Status = DeviceStatuses.Offline },
                    new ParkingDevice { ParkingLotId = lot.Id, Name = "Bộ điều khiển Cảm biến Ô đỗ", DeviceType = DeviceTypes.Sensor, Location = "Toàn bãi", Status = DeviceStatuses.Offline }
                });
            }
            context.ParkingDevices.AddRange(devices);
            context.SaveChanges();
        }

        // Seed bảng ServicePackages (3 gói: Basic, Pro, Enterprise) & đồng bộ vào ParkingLots
        if (!context.ServicePackages.Any())
        {
            context.ServicePackages.AddRange(
                new ServicePackage
                {
                    PackageName = "Gói Cơ bản (Basic)",
                    Description = "Quản lý bãi ô tô, nhận diện biển số bằng ảnh/video/webcam, đếm sức chứa và đối soát phí mô phỏng.",
                    Price = 500000m,
                    DurationDays = 30,
                    MaxParkingLots = 1,
                    MaxSlotsPerLot = 50,
                    MaxLanes = 2,
                    MaxStaff = 2,
                    AllowAutoBarrier = false,
                    AllowSlotSensor = false,
                    AllowExportReport = false,
                    IsActive = true
                },
                new ServicePackage
                {
                    PackageName = "Gói Tiêu chuẩn (Pro)",
                    Description = "Quản lý bãi ô tô với sơ đồ, camera/OCR, phân ca trực và nhật ký vận hành.",
                    Price = 1500000m,
                    DurationDays = 30,
                    MaxParkingLots = 3,
                    MaxSlotsPerLot = 200,
                    MaxLanes = 6,
                    MaxStaff = 10,
                    AllowAutoBarrier = true,
                    AllowSlotSensor = true,
                    AllowExportReport = false,
                    IsActive = true
                },
                new ServicePackage
                {
                    PackageName = "Gói Doanh nghiệp (Enterprise)",
                    Description = "Quản lý nhiều bãi ô tô, theo dõi sức chứa, lịch sử gửi xe, báo cáo doanh thu trong hệ thống và đối soát mô phỏng.",
                    Price = 3500000m,
                    DurationDays = 30,
                    MaxParkingLots = null,
                    MaxSlotsPerLot = null,
                    MaxLanes = null,
                    MaxStaff = null,
                    AllowAutoBarrier = true,
                    AllowSlotSensor = true,
                    AllowExportReport = true,
                    IsActive = true
                }
            );
            context.SaveChanges();
        }

        var unlinkedLots = context.ParkingLots.Where(p => p.ServicePackageId == null).ToList();
        if (unlinkedLots.Any())
        {
            var packages = context.ServicePackages.ToList();
            var basic = packages.FirstOrDefault(p => p.PackageName.Contains("Basic"));
            var pro = packages.FirstOrDefault(p => p.PackageName.Contains("Pro"));
            var ent = packages.FirstOrDefault(p => p.PackageName.Contains("Enterprise"));

            foreach (var lot in unlinkedLots)
            {
                ServicePackage? target = (lot.Name.Contains("Demo CAD") || lot.Name == "Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh") ? ent
                    : lot.Name.Contains("Vincom") ? pro
                    : basic ?? pro ?? ent;

                if (target != null)
                {
                    lot.ServicePackageId = target.PackageId;
                    lot.ServicePlanName = target.PackageName;
                }
            }
            context.SaveChanges();
        }
    }

    // The administrator sets each demo owner’s password, then owners set their staff passwords.
    private static string SeedPassword() =>
        PasswordHelper.HashPassword(Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));

    private static void SeedBaseData(AppDbContext context, string adminPassword, bool balanced)
    {

        var admin = new User
        {
            Email = "admin@smartparking.vn",
            PasswordHash = PasswordHelper.HashPassword(adminPassword),
            FullName = "Quản trị viên Hệ thống",
            Phone = "0901000001",
            Role = UserRoles.Admin,
            IsActive = true
        };

        var owner = new User
        {
            Email = "owner@smartparking.vn",
            PasswordHash = SeedPassword(),
            FullName = "Nguyễn Văn Chủ Bãi",
            Phone = "0902000002",
            Role = UserRoles.Owner,
            IsActive = true
        };

        var owner1 = new User
        {
            Email = "owner1@smartparking.vn",
            PasswordHash = SeedPassword(),
            FullName = "Lê Minh Chủ Bãi Trung Tâm",
            Phone = "0902000011",
            Role = UserRoles.Owner,
            IsActive = true
        };

        var owner2 = new User
        {
            Email = "owner2@smartparking.vn",
            PasswordHash = SeedPassword(),
            FullName = "Trần Hoàng Chủ Bãi Vincom",
            Phone = "0902000012",
            Role = UserRoles.Owner,
            IsActive = true
        };

        context.Users.AddRange(admin, owner, owner1, owner2);
        context.SaveChanges();

        var lot1 = new ParkingLot
        {
            DemoLocation = true, UsesMap = false, Capacity = 10, GateLatitude = 18.6746, GateLongitude = 105.6923,
            OwnerId = owner1.Id,
            Name = "Bãi đỗ ô tô Trung Tâm TP. Vinh",
            Address = "123 Lê Lợi, TP. Vinh, Nghệ An",
            OpenHours = "06:00 - 23:00",
            Status = ParkingLotStatuses.Approved,
            GraceMinutes = 0,
            UnitMinutes = 60,
            PricePerUnit = 25000m,
            MaxDailyPrice = 200000m,
            ExitWindowMinutes = 15,
            StaleSessionHours = 24
        };

        var lot2 = new ParkingLot
        {
            DemoLocation = true, UsesMap = true, GateLatitude = 18.6681, GateLongitude = 105.6805,
            OwnerId = owner2.Id,
            Name = "Bãi đỗ ô tô Vincom Vinh",
            Address = "Quang Trung, TP. Vinh, Nghệ An",
            OpenHours = "24/7",
            Status = ParkingLotStatuses.Approved,
            GraceMinutes = 0,
            UnitMinutes = 60,
            PricePerUnit = 30000m,
            MaxDailyPrice = 250000m,
            ExitWindowMinutes = 15,
            StaleSessionHours = 24
        };

        context.ParkingLots.AddRange(lot1, lot2);
        context.SaveChanges();

        var staff1 = new User
        {
            Email = "staff@smartparking.vn",
            PasswordHash = SeedPassword(),
            FullName = "Trần Thị Nhân Viên",
            Phone = "0903000003",
            Role = UserRoles.Staff,
            IsActive = true,
            ParkingLotId = lot1.Id
        };

        var staff2 = new User
        {
            Email = "staff2@smartparking.vn",
            PasswordHash = SeedPassword(),
            FullName = "Phạm Hoàng Bảo Vệ",
            Phone = "0903000005",
            Role = UserRoles.Staff,
            IsActive = true,
            ParkingLotId = lot2.Id
        };

        context.Users.AddRange(staff1, staff2);
        context.SaveChanges();

        var now = DateTime.Now;
        context.ParkingSessions.AddRange(
            new ParkingSession
            {
                ParkingLotId = lot1.Id,
                Vehicle = new Vehicle { Plate = "37A12345" },
                LicensePlateNormalized = "37A12345",
                Status = SessionStatuses.Parking,
                CheckInAt = now.AddHours(-2).AddMinutes(-10),
                CreatedAt = now.AddHours(-2).AddMinutes(-10),
                UpdatedAt = now
            },
            new ParkingSession
            {
                ParkingLotId = lot1.Id,
                Vehicle = new Vehicle { Plate = "37A88888" },
                LicensePlateNormalized = "37A88888",
                Status = SessionStatuses.Parking,
                CheckInAt = now.AddMinutes(-5),
                CreatedAt = now.AddMinutes(-5),
                UpdatedAt = now
            },
            new ParkingSession
            {
                ParkingLotId = lot1.Id,
                Vehicle = new Vehicle { Plate = "30A99999" },
                LicensePlateNormalized = "30A99999",
                Status = SessionStatuses.Parking,
                CheckInAt = balanced ? now.AddMinutes(-35) : now.AddHours(-30),
                Note = balanced ? "Lượt mẫu" : "Phiên treo mẫu > 24h",
                CreatedAt = balanced ? now.AddMinutes(-35) : now.AddHours(-30),
                UpdatedAt = now
            },
            new ParkingSession
            {
                ParkingLotId = lot1.Id,
                Vehicle = new Vehicle { Plate = "37A56789" },
                LicensePlateNormalized = "37A56789",
                Status = SessionStatuses.Completed,
                CheckInAt = now.AddDays(-1).AddHours(-2),
                PaidAt = now.AddDays(-1),
                CheckOutAt = now.AddDays(-1).AddMinutes(5),
                AmountPaid = 50000m,
                Transactions = balanced ? new List<PaymentTransaction>
                {
                    new() { Method="CASH", PaymentRef="DEMO-BALANCED-01", Amount=50000m,
                        Status=PaymentStatuses.Completed, IsSimulated=true,
                        CreatedAt=now.AddDays(-1), PaidAt=now.AddDays(-1) }
                } : new List<PaymentTransaction>(),
                CreatedAt = now.AddDays(-1).AddHours(-2),
                UpdatedAt = now.AddDays(-1)
            }
        );
        context.SaveChanges();
    }

    private static void SeedCadDemoLot(AppDbContext context)
    {
        var owner = context.Users.FirstOrDefault(u => u.Email == "owner@smartparking.vn")
                    ?? context.Users.FirstOrDefault(u => u.Role == UserRoles.Owner);
        if (owner == null) return;

        var cadLot = new ParkingLot
        {
            DemoLocation = true, UsesMap = true, GateLatitude = 18.6712, GateLongitude = 105.6941,
            OwnerId = owner.Id,
            Name = "Bãi đỗ xe Hầm Ngầm Quảng Trường Vinh",
            Address = "Số 2 Trường Thi, TP. Vinh, Nghệ An",
            OpenHours = "24/7",
            Status = ParkingLotStatuses.Approved,
            GraceMinutes = 0,
            UnitMinutes = 60,
            PricePerUnit = 20000m,
            MaxDailyPrice = 160000m,
            ExitWindowMinutes = 15,
            StaleSessionHours = 24,
            MapRows = 9,
            MapCols = 14
        };

        context.ParkingLots.Add(cadLot);
        context.SaveChanges();

        var cells = new List<ParkingMapCell>();
        // Ma trận CAD 9x14:
        // Hàng 0 & 8: Tường bao (WALL)
        // Cột 0: Tường bao, trừ (3,0) = ENTRANCE (Cổng vào) và (7,0) = EXIT (Cổng ra)
        // Hàng 3 & Hàng 7 (cột 1..12) + Cột 1 & Cột 12 (hàng 1..7): Làn đường (ROAD)
        // Hàng 1-2 (cột 2..11): Khu A (A1..A10) & Khu B (B1..B10)
        // Hàng 5-6 (cột 2..11): Khu C (C1..C8) + Cột trụ bê tông (WALL)
        var occupiedCodes = new HashSet<string> { "A1", "A2", "A4", "B1", "B3", "C1", "C2" };
        int aIdx = 1, bIdx = 1, cIdx = 1;

        for (int r = 0; r < 9; r++)
        {
            for (int c = 0; c < 14; c++)
            {
                string type = MapCellTypes.Wall;
                string? code = null;
                string? zone = null;
                string status = SlotStatuses.Available;

                if (r == 3 && c == 0)
                {
                    type = MapCellTypes.Entrance;
                    code = "VÀO";
                }
                else if (r == 3 && c == 12)
                {
                    type = MapCellTypes.RampUp;
                    code = "LÊN T2";
                }
                else if (r == 7 && c == 0)
                {
                    type = MapCellTypes.Exit;
                    code = "RA";
                }
                else if (r == 0 || r == 8 || c == 0 || c == 13)
                {
                    type = MapCellTypes.Wall;
                }
                else if (r == 3 || r == 7 || c == 1 || c == 12)
                {
                    type = MapCellTypes.Road;
                }
                else if (r == 4 && (c == 6 || c == 7))
                {
                    // Đường nối giữa 2 làn
                    type = MapCellTypes.Road;
                }
                else if (r == 4)
                {
                    type = MapCellTypes.Wall; // Dải phân cách / cột bê tông
                }
                else if (r == 1)
                {
                    if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) { type = MapCellTypes.Road; }
                    else
                    {
                        type = MapCellTypes.Slot;
                        code = $"A{aIdx++}";
                        zone = "Khu A";
                    }
                }
                else if (r == 2)
                {
                    if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) { type = MapCellTypes.Road; }
                    else
                    {
                        type = MapCellTypes.Slot;
                        code = $"B{bIdx++}";
                        zone = "Khu B";
                    }
                }
                else if (r == 5 || r == 6)
                {
                    if (c == 4 || c == 9) { type = MapCellTypes.Wall; } // Cột trụ hầm
                    else if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) { type = MapCellTypes.Road; }
                    else
                    {
                        type = MapCellTypes.Slot;
                        code = $"C{cIdx++}";
                        zone = "Khu C";
                    }
                }

                if (type == MapCellTypes.Slot && code != null && occupiedCodes.Contains(code))
                {
                    status = SlotStatuses.Occupied;
                }

                cells.Add(new ParkingMapCell
                {
                    ParkingLotId = cadLot.Id,
                    Floor = 1,
                    Row = r,
                    Col = c,
                    CellType = type,
                    SlotCode = code,
                    Zone = zone,
                    Status = status
                });
            }
        }

        context.ParkingMapCells.AddRange(cells);
        context.SaveChanges();

        EnsureFloor1RampAndSeedFloor2(context, cadLot.Id);

        if (!context.Users.Any(u => u.Email == "staff3@smartparking.vn"))
        {
            context.Users.Add(new User
            {
                Email = "staff3@smartparking.vn",
                PasswordHash = SeedPassword(),
                FullName = "Lê Minh Bảo Vệ Hầm CAD",
                Phone = "0903000009",
                Role = UserRoles.Staff,
                IsActive = true,
                ParkingLotId = cadLot.Id
            });
        }

        context.SaveChanges();
    }

    private static void EnsureFloor1RampAndSeedFloor2(AppDbContext context, int cadLotId)
    {
        // Đảm bảo ô (3,12) ở Tầng 1 là RAMP_UP
        var ramp1 = context.ParkingMapCells.FirstOrDefault(c => c.ParkingLotId == cadLotId && c.Floor == 1 && c.Row == 3 && c.Col == 12);
        if (ramp1 != null && ramp1.CellType != MapCellTypes.RampUp)
        {
            ramp1.CellType = MapCellTypes.RampUp;
            ramp1.SlotCode = "LÊN T2";
            context.SaveChanges();
        }

        if (context.ParkingMapCells.Any(c => c.ParkingLotId == cadLotId && c.Floor == 2))
            return;

        var floor2Cells = new List<ParkingMapCell>();
        var occupiedFloor2 = new HashSet<string> { "T2-A1", "T2-B2", "T2-C1" };
        int aIdx = 1, bIdx = 1, cIdx = 1;

        for (int r = 0; r < 9; r++)
        {
            for (int c = 0; c < 14; c++)
            {
                string type = MapCellTypes.Wall;
                string? code = null;
                string? zone = null;
                string status = SlotStatuses.Available;

                if (r == 3 && c == 12)
                {
                    type = MapCellTypes.RampDown;
                    code = "XUỐNG T1";
                }
                else if (r == 0 || r == 8 || c == 0 || c == 13)
                {
                    type = MapCellTypes.Wall;
                }
                else if (r == 3 || r == 7 || c == 1 || c == 12)
                {
                    type = MapCellTypes.Road;
                }
                else if (r == 4 && (c == 6 || c == 7))
                {
                    type = MapCellTypes.Road;
                }
                else if (r == 4)
                {
                    type = MapCellTypes.Wall;
                }
                else if (r == 1)
                {
                    if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) type = MapCellTypes.Road;
                    else { type = MapCellTypes.Slot; code = $"T2-A{aIdx++}"; zone = "Tầng 2 - Khu A"; }
                }
                else if (r == 2)
                {
                    if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) type = MapCellTypes.Road;
                    else { type = MapCellTypes.Slot; code = $"T2-B{bIdx++}"; zone = "Tầng 2 - Khu B"; }
                }
                else if (r == 5 || r == 6)
                {
                    if (c == 4 || c == 9) type = MapCellTypes.Wall;
                    else if (c == 6 || c == 7 || (r == 2 && (c == 3 || c == 10))) type = MapCellTypes.Road;
                    else { type = MapCellTypes.Slot; code = $"T2-C{cIdx++}"; zone = "Tầng 2 - Khu C"; }
                }

                if (type == MapCellTypes.Slot && code != null && occupiedFloor2.Contains(code))
                {
                    status = SlotStatuses.Occupied;
                }

                floor2Cells.Add(new ParkingMapCell
                {
                    ParkingLotId = cadLotId,
                    Floor = 2,
                    Row = r,
                    Col = c,
                    CellType = type,
                    SlotCode = code,
                    Zone = zone,
                    Status = status
                });
            }
        }

        context.ParkingMapCells.AddRange(floor2Cells);
        context.SaveChanges();
    }

    private static void SeedStandardLotMap(AppDbContext context, ParkingLot lot)
    {
        const int rows = 7;
        const int cols = 10;
        lot.MapRows = rows;
        lot.MapCols = cols;

        var cells = new List<ParkingMapCell>();
        int aIdx = 1, bIdx = 1;
        var occupied = new HashSet<string> { "A1", "B2" };

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                string type = MapCellTypes.Wall;
                string? code = null;
                string? zone = null;
                string status = SlotStatuses.Available;

                if (r == 3 && c == 0) { type = MapCellTypes.Entrance; code = "VÀO"; }
                else if (r == 5 && c == 0) { type = MapCellTypes.Exit; code = "RA"; }
                else if (r == 0 || r == rows - 1 || c == 0 || c == cols - 1) { type = MapCellTypes.Wall; }
                else if (r == 3 || r == 5 || c == 1 || c == cols - 2) { type = MapCellTypes.Road; }
                else if (r == 1) { type = MapCellTypes.Wall; }
                else if (r == 2)
                {
                    type = MapCellTypes.Slot;
                    code = $"A{aIdx++}";
                    zone = "Khu A";
                }
                else if (r == 4)
                {
                    if (c == 4 || c == 5) type = MapCellTypes.Road;
                    else
                    {
                        type = MapCellTypes.Slot;
                        code = $"B{bIdx++}";
                        zone = "Khu B";
                    }
                }

                if (type == MapCellTypes.Slot && code != null && occupied.Contains(code))
                {
                    status = SlotStatuses.Occupied;
                }

                cells.Add(new ParkingMapCell
                {
                    ParkingLotId = lot.Id,
                    Floor = 1,
                    Row = r,
                    Col = c,
                    CellType = type,
                    SlotCode = code,
                    Zone = zone,
                    Status = status
                });
            }
        }

        context.ParkingMapCells.AddRange(cells);
        context.SaveChanges();
    }
}
