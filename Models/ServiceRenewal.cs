using System.ComponentModel.DataAnnotations;

namespace SmartParking.Models;

public static class RenewalSources
{
    public const string DemoRenewal = "DEMO_RENEWAL";
    public const string AdminAdjust = "ADMIN_ADJUST";
}

public class ServiceRenewal
{
    public long Id { get; set; }

    public Guid RequestId { get; set; } = Guid.NewGuid();

    public int ParkingLotId { get; set; }
    public ParkingLot? ParkingLot { get; set; }

    public int? PackageId { get; set; }
    public ServicePackage? Package { get; set; }

    [Required, MaxLength(120)]
    public string PackageName { get; set; } = string.Empty;

    public decimal UnitPrice { get; set; }
    public int Periods { get; set; }
    public decimal Amount { get; set; }

    public DateTime PreviousExpiresAt { get; set; }
    public DateTime NewExpiresAt { get; set; }

    [Required, MaxLength(24)]
    public string Source { get; set; } = RenewalSources.DemoRenewal;

    public bool IsSimulated { get; set; } = true;

    public int ActorId { get; set; }

    [Required, MaxLength(20)]
    public string ActorRole { get; set; } = UserRoles.Owner;

    [MaxLength(200)]
    public string? Reason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
