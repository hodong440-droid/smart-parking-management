using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace SmartParking.Models;

[PrimaryKey(nameof(UserId), nameof(ParkingLotId), nameof(Kind))]
public sealed class AlertRead
{
    public int UserId { get; set; }
    public int ParkingLotId { get; set; }
    [MaxLength(16)] public string Kind { get; set; } = "";
    [MaxLength(64)] public string Revision { get; set; } = "";
    public DateTime ReadUtc { get; set; }
}
