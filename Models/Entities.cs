using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public static class UserRoles
{
    public const string Admin = "ADMIN";
    public const string Owner = "OWNER";
    public const string Staff = "STAFF";
}

public static class ParkingLotStatuses
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Suspended = "SUSPENDED";
}

public static class SessionStatuses
{
    public const string Parking = "PARKING";
    public const string Paid = "PAID";
    public const string Completed = "COMPLETED";
    public const string Expired = "EXPIRED";
    public const string Cancelled = "CANCELLED";
}

public static class PaymentStatuses
{
    public const string Pending = "PENDING";
    public const string Completed = "COMPLETED";
    public const string Failed = "FAILED";
}

public static class DeviceTypes
{
    public const string CameraAnpr = "CAMERA_ANPR";
    public const string Barrier = "BARRIER";
    public const string Sensor = "SENSOR";
}

public static class DeviceStatuses
{
    public const string Online = "ONLINE";
    public const string Offline = "OFFLINE";
    public const string Maintenance = "MAINTENANCE";
}

public class User
{
    public int Id { get; set; }

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [ConcurrencyCheck]
    public Guid SessionVersion { get; set; } = Guid.NewGuid();

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Role { get; set; } = UserRoles.Staff;

    public bool IsActive { get; set; } = true;

    public int? ParkingLotId { get; set; }
    public ParkingLot? AssignedParkingLot { get; set; }

    [MaxLength(50)]
    public string? Shift { get; set; } = "Sáng (06:00 - 14:00)";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ICollection<ParkingLot> OwnedParkingLots { get; set; } = new List<ParkingLot>();
}

public static class MapCellTypes
{
    public const string Empty = "EMPTY";
    public const string Road = "ROAD";
    public const string Slot = "SLOT";
    public const string Entrance = "ENTRANCE";
    public const string Exit = "EXIT";
    public const string Wall = "WALL";
    public const string RampUp = "RAMP_UP";
    public const string RampDown = "RAMP_DOWN";
}

public static class SlotStatuses
{
    public const string Available = "AVAILABLE";
    public const string Occupied = "OCCUPIED";
    public const string Maintenance = "MAINTENANCE";
}

public class ParkingLot
{
    public bool UsesMap { get; set; } = false;
    public bool OutdoorSingleLevel { get; set; }
    public bool AiSlotMonitoringEnabled { get; set; }
    public int? Capacity { get; set; }
    public double? GateLatitude { get; set; }
    public double? GateLongitude { get; set; }
    public bool DemoLocation { get; set; }
    public DateTime? GateVerifiedUtc { get; set; }
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public int Id { get; set; }

    public int OwnerId { get; set; }
    public User? Owner { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(250)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(100)]
    public string OpenHours { get; set; } = "06:00 - 23:00";

    [Required, MaxLength(20)]
    public string Status { get; set; } = ParkingLotStatuses.Pending;

    [MaxLength(200)]
    public string? StatusReason { get; set; }

    // Quy tắc tính giá Ô tô theo block thời gian (mô hình ETC)
    public int GraceMinutes { get; set; } = 0;
    public int UnitMinutes { get; set; } = 60;
    public decimal PricePerUnit { get; set; } = 25000m;
    public decimal? MaxDailyPrice { get; set; } = 200000m;
    public int ExitWindowMinutes { get; set; } = 15;
    public int StaleSessionHours { get; set; } = 24;

    // Kích thước lưới bản đồ CAD nội bộ (0 = chưa có bản đồ CAD)
    public int MapRows { get; set; } = 0;
    public int MapCols { get; set; } = 0;

    // Gói dịch vụ nền tảng & Cấu hình tài khoản nhận tiền của bãi
    public int? ServicePackageId { get; set; }
    public ServicePackage? ServicePackage { get; set; }

    [MaxLength(100)]
    public string ServicePlanName { get; set; } = "Gói Tiêu chuẩn (Pro)";
    public DateTime ServicePlanExpiresAt { get; set; } = SmartParking.Services.PlanExpiry.Now.AddYears(1);

    [MaxLength(80)]
    public string? BankName { get; set; } = "MBBank";
    [MaxLength(40)]
    public string? BankAccountNumber { get; set; } = "0902000002";
    [MaxLength(120)]
    public string? BankAccountName { get; set; } = "NGUYEN VAN CHU BAI";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ICollection<User> StaffMembers { get; set; } = new List<User>();
    public ICollection<ParkingSession> Sessions { get; set; } = new List<ParkingSession>();
    public ICollection<ParkingMapCell> MapCells { get; set; } = new List<ParkingMapCell>();
    public ICollection<ParkingDevice> Devices { get; set; } = new List<ParkingDevice>();
    public ICollection<Incident> Incidents { get; set; } = new List<Incident>();
    public ICollection<ServiceRenewal> ServiceRenewals { get; set; } = new List<ServiceRenewal>();
}

public sealed class GateCamera
{
    public int DeviceId { get; set; }
    public ParkingDevice Device { get; set; } = null!;
    [MaxLength(32)] public string GateCode { get; set; } = "";
    [MaxLength(8)] public string Direction { get; set; } = "";
}

public class ParkingDevice
{
    public GateCamera? Gate { get; set; }
    public int Id { get; set; }

    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }

    [Required, MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string DeviceType { get; set; } = DeviceTypes.CameraAnpr;

    [MaxLength(100)]
    public string Location { get; set; } = "Cổng VÀO";

    [MaxLength(500)]
    public string? StreamUrl { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = DeviceStatuses.Online;

    public DateTime LastCheckedAt { get; set; } = DateTime.Now;
}

public class ServicePackage
{
    public int PackageId { get; set; }

    [Required, MaxLength(120)]
    public string PackageName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public int DurationDays { get; set; } = 30;

    // null = Không giới hạn
    public int? MaxParkingLots { get; set; }
    public int? MaxSlotsPerLot { get; set; }
    public int? MaxLanes { get; set; }
    public int? MaxStaff { get; set; }

    public bool AllowAutoBarrier { get; set; }
    public bool AllowSlotSensor { get; set; }
    public bool AllowExportReport { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ParkingLot> ParkingLots { get; set; } = new List<ParkingLot>();
}

public class ParkingMapCell
{
    public long Id { get; set; }

    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }

    public int Floor { get; set; } = 1;
    public int Row { get; set; }
    public int Col { get; set; }

    [Required, MaxLength(20)]
    public string CellType { get; set; } = MapCellTypes.Road;

    [MaxLength(20)]
    public string? SlotCode { get; set; }

    [MaxLength(50)]
    public string? Zone { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = SlotStatuses.Available;
}

public sealed class Vehicle
{
    public long Id { get; set; }

    [Required, MaxLength(20)]
    public string Plate { get; set; } = string.Empty;
}

public class ParkingSession
{
    [MaxLength(64)] public string? PhoneKey { get; set; }
    public Guid Ticket { get; set; } = Guid.NewGuid();
    public long? SlotId { get; set; }
    public ParkingMapCell? Slot { get; set; }
    public DateTime? SlotObservedUtc { get; set; }
    [MaxLength(20)] public string? SlotSource { get; set; }
    public double? SlotConfidence { get; set; }
    public int? SlotCameraId { get; set; }
    public bool NeedsReview { get; set; }
    public long Id { get; set; }

    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }

    public long VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public string VehicleCode => $"XE{VehicleId:D6}";

    [Required, MaxLength(20)]
    public string LicensePlateNormalized { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Status { get; set; } = SessionStatuses.Parking;

    public DateTime CheckInAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? CheckOutAt { get; set; }

    public decimal AmountDue { get; set; }
    public decimal AmountPaid { get; set; }

    public decimal? QuotedAmount { get; set; }
    public DateTime? QuoteExpiresAt { get; set; }

    // Bản chụp biểu giá và phiên bản quy tắc lúc xe vào (0 = quy tắc cũ, 1 = D01)
    public int PricingVersion { get; set; }
    public decimal? AppliedPricePerUnit { get; set; }
    public int? AppliedUnitMinutes { get; set; }
    public int? AppliedGraceMinutes { get; set; }
    public decimal? AppliedMaxDailyPrice { get; set; }
    public int? AppliedExitWindowMinutes { get; set; }

    [MaxLength(500)]
    public string? EntryImageUrl { get; set; }

    [MaxLength(500)]
    public string? ExitImageUrl { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    public ICollection<PaymentTransaction> Transactions { get; set; } = new List<PaymentTransaction>();
}

public sealed class GatePhoto
{
    [Key] public long SessionId { get; set; }
    public ParkingSession Session { get; set; } = null!;
    public byte[] Jpeg { get; set; } = [];
}

public class PaymentTransaction
{
    [MaxLength(20)] public string? Method { get; set; }
    public int? CollectedById { get; set; }
    public bool IsSimulated { get; set; } = true;
    public long Id { get; set; }

    public long SessionId { get; set; }
    public ParkingSession? Session { get; set; }

    [Required, MaxLength(50)]
    public string PaymentRef { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = PaymentStatuses.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PaidAt { get; set; }
}

public static class SlotSources
{
    public const string Auto = "AUTO";
    public const string CameraAi = "CAMERA_AI";
    public const string StaffManual = "STAFF_MANUAL";
}

public static class SlotObservationStatuses
{
    public const string Confirmed = "CONFIRMED";
    public const string PendingReview = "PENDING_REVIEW";
    public const string Rejected = "REJECTED";
    public const string IgnoredStale = "IGNORED_STALE";
    public const string IgnoredDuplicate = "IGNORED_DUPLICATE";
    public const string IgnoredConflict = "IGNORED_CONFLICT";
}

public sealed class SlotCameraRoi
{
    public int Id { get; set; }
    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }
    public int DeviceId { get; set; }
    public ParkingDevice? Device { get; set; }
    public long SlotId { get; set; }
    public ParkingMapCell? Slot { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class SlotObservation
{
    public long Id { get; set; }
    public Guid EventId { get; set; } = Guid.NewGuid();
    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }
    public int DeviceId { get; set; }
    public ParkingDevice? Device { get; set; }
    public long SlotId { get; set; }
    public ParkingMapCell? Slot { get; set; }
    public long? SessionId { get; set; }
    public ParkingSession? Session { get; set; }
    [MaxLength(20)] public string? PlateNormalized { get; set; }
    public double Confidence { get; set; }
    public int StableFrames { get; set; }
    public DateTime ObservedUtc { get; set; } = DateTime.UtcNow;
    [Required, MaxLength(30)] public string Status { get; set; } = SlotObservationStatuses.PendingReview;
    [MaxLength(250)] public string? Note { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
