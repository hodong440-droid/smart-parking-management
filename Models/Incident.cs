using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public static class IncidentKinds
{
    public const string HoldSuspended = "HOLD_SUSPENDED";
    public const string ArrivedOverdue = "ARRIVED_OVERDUE";
    public const string StaleSession = "STALE_SESSION";
    public const string CapacityMismatch = "CAPACITY_MISMATCH";
    public const string GateDispute = "GATE_DISPUTE";
}

public static class IncidentStatuses
{
    public const string Open = "OPEN";
    public const string InProgress = "IN_PROGRESS";
    public const string Resolved = "RESOLVED";
}

public static class IncidentResolutions
{
    public const string CancelHold = "CANCEL_HOLD";
    public const string ExpiredBeforeAction = "EXPIRED_BEFORE_ACTION";
    public const string ConfirmEntered = "CONFIRM_ENTERED";
    public const string ConfirmNotEntered = "CONFIRM_NOT_ENTERED";
    public const string EscalateOwner = "ESCALATE_OWNER";
    public const string VerifiedStillParked = "VERIFIED_STILL_PARKED";
    public const string Reconciled = "RECONCILED";
}

public class Incident
{
    public long Id { get; set; }

    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }

    [Required, MaxLength(32)]
    public string Kind { get; set; } = IncidentKinds.GateDispute;

    [Required, MaxLength(32)]
    public string TargetType { get; set; } = "ParkingLot";

    public long TargetId { get; set; }

    [Required, MaxLength(16)]
    public string Status { get; set; } = IncidentStatuses.Open;

    [ConcurrencyCheck]
    public Guid Version { get; set; } = Guid.NewGuid();

    [Required, MaxLength(200)]
    public string Summary { get; set; } = string.Empty;

    public int? ClaimedById { get; set; }
    public int? ResolvedById { get; set; }

    [MaxLength(32)]
    public string? Resolution { get; set; }

    [MaxLength(200)]
    public string? Conclusion { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedUtc { get; set; }
    public DateTime? ResolvedUtc { get; set; }
}
