using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public class Reservation
{
    public const string Held = "HELD", Arrived = "ARRIVED", Used = "USED", Expired = "EXPIRED", Cancelled = "CANCELLED";
    public long Id { get; set; }
    public Guid RequestId { get; set; }
    public Guid Code { get; set; } = Guid.NewGuid();
    public int ParkingLotId { get; set; }
    public ParkingLot ParkingLot { get; set; } = null!;
    [MaxLength(64)] public string PhoneKey { get; set; } = "";
    [MaxLength(20)] public string Plate { get; set; } = "";
    [MaxLength(12)] public string Status { get; set; } = Held;
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? ArrivedUtc { get; set; }
    public int DistanceMeters { get; set; }
    public int TravelSeconds { get; set; }
    public bool IsDemo { get; set; }
    public long? SessionId { get; set; }
    public ParkingSession? Session { get; set; }
    [MaxLength(160)] public string? ResolutionReason { get; set; }
    public int? ResolvedById { get; set; }
    public DateTime? ResolvedUtc { get; set; }

    // One simulated deposit per reservation, keyed by the unique RequestId.
    public const decimal FixedDeposit = 10000m;
    public const int DepositHoldMinutes = 30;
    public const string DepositHeld = "HELD", DepositApplied = "APPLIED",
        DepositRefunded = "REFUNDED", DepositForfeited = "FORFEITED";
    public decimal DepositAmount { get; set; }
    [MaxLength(12)] public string? DepositStatus { get; set; }
    public DateTime? DepositPaidUtc { get; set; }
    public DateTime? DepositResolvedUtc { get; set; }
    public decimal DepositCredit { get; set; }
    public decimal DepositRefund { get; set; }

    public void RefundDeposit(DateTime utc)
    {
        if (DepositStatus != DepositHeld) return;
        DepositStatus = DepositRefunded;
        DepositRefund = DepositAmount;
        DepositResolvedUtc = utc;
    }

    public decimal ApplyDeposit(decimal maximumCredit, DateTime utc)
    {
        if (DepositStatus != DepositHeld) return 0m;
        DepositCredit = Math.Clamp(maximumCredit, 0m, DepositAmount);
        DepositRefund = DepositAmount - DepositCredit;
        DepositStatus = DepositCredit > 0 ? DepositApplied : DepositRefunded;
        DepositResolvedUtc = utc;
        return DepositCredit;
    }

    public bool TryArrive(DateTime utc)
    {
        if (!Active(utc)) return false;
        if (Status == Arrived) return true;
        Status = Arrived;
        ArrivedUtc = utc;
        if (ExpiresUtc < utc.AddMinutes(3)) ExpiresUtc = utc.AddMinutes(3);
        return true;
    }

    public bool Active(DateTime utc) => Status == Arrived || (Status == Held && ExpiresUtc > utc);
}
