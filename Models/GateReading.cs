using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public sealed class GateReading
{
    public const int RetentionDays = 30;
    public const string AutomaticReason = "Nhận diện cổng tự động (mô phỏng)";
    public long SessionId { get; set; }
    public ParkingSession Session { get; set; } = null!;
    public bool IsExit { get; set; }
    public Guid RequestId { get; set; }
    public int? StaffId { get; set; }
    public DateTime RecordedUtc { get; set; }
    [MaxLength(12)] public string? OcrPlate { get; set; }
    [MaxLength(12)] public string ConfirmedPlate { get; set; } = "";
    public int? Confidence { get; set; }
    [MaxLength(140)] public string? Reason { get; set; }
}
