using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public sealed class AuditEvent
{
    public long Id { get; set; }
    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;
    public Guid CorrelationId { get; set; }
    public int? ActorId { get; set; }
    [MaxLength(20)] public string ActorRole { get; set; } = "SYSTEM";
    public int? ParkingLotId { get; set; }
    [MaxLength(48)] public string Action { get; set; } = "";
    [MaxLength(32)] public string TargetType { get; set; } = "";
    public long TargetId { get; set; }
    [MaxLength(160)] public string Reason { get; set; } = "";
    [MaxLength(1000)] public string Changes { get; set; } = "";
    [MaxLength(16)] public string Result { get; set; } = "SUCCESS";
}
