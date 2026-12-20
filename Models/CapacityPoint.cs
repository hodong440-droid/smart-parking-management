namespace SmartParking.Models;

public sealed class CapacityPoint
{
    public long Id { get; set; }
    public int ParkingLotId { get; set; }
    public DateTime EffectiveUtc { get; set; }
    public int Spaces { get; set; }
}
