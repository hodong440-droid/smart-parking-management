using SmartParking.Models;

namespace SmartParking.Services;

public sealed class LotTerms
{
    public string? Name { get; set; }
    public string? Address { get; set; }
    public string? OpenHours { get; set; }
    public decimal? PricePerUnit { get; set; }
    public int? GraceMinutes { get; set; }
    public int? UnitMinutes { get; set; }
    public decimal? MaxDailyPrice { get; set; }
    public int? ExitWindowMinutes { get; set; }
    public bool ConfirmFree { get; set; }

    public static string Revision(ParkingLot lot)
    {
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {
            lot.Name, lot.Address, lot.OpenHours, lot.PricePerUnit, lot.UnitMinutes,
            lot.GraceMinutes, lot.MaxDailyPrice, lot.ExitWindowMinutes, lot.GateLatitude,
            lot.GateLongitude, lot.DemoLocation, lot.UsesMap, lot.MapRows
        });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    public static void RequireCurrent(ParkingLot lot, string? revision)
    {
        if (revision != null && revision != Revision(lot))
            throw new ParkingRule("Thông tin bãi hoặc giá đã đổi. Đóng cửa sổ, xem lại giá và xác nhận lại.");
    }

    public static void ValidatePrice(decimal price, int grace, int unit, decimal? cap, int exit)
    {
        if (price < 0 || price > 9999999999999999m || price != decimal.Truncate(price))
            throw new ParkingRule("Đơn giá phải là số nguyên đồng không âm.");
        if (cap is decimal limit && (limit <= 0 || limit > 9999999999999999m || limit != decimal.Truncate(limit)))
            throw new ParkingRule("Trần 24 giờ phải là số nguyên đồng lớn hơn 0. Để trống nếu không giới hạn.");
        if (grace < 0 || unit <= 0 || exit <= 0)
            throw new ParkingRule("Phút miễn phí không được âm. Đơn vị tính và hạn ra phải lớn hơn 0 phút.");
    }

    public void Apply(ParkingLot lot, DateTime utc)
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length > 150 ||
            string.IsNullOrWhiteSpace(Address) || Address.Trim().Length > 250)
            throw new ParkingRule("Nhập tên bãi tối đa 150 ký tự và địa chỉ tối đa 250 ký tự.");
        if (PricePerUnit is not decimal price || GraceMinutes is not int grace ||
            UnitMinutes is not int unit || ExitWindowMinutes is not int exit)
            throw new ParkingRule("Nhập đủ đơn giá, đơn vị tính, phút miễn phí và hạn ra.");
        ValidatePrice(price, grace, unit, MaxDailyPrice, exit);
        if (grace != 0 || unit != 60)
            throw new ParkingRule("Bãi đỗ tính phí từ lúc vào, làm tròn theo mỗi 60 phút; không miễn phút đầu.");
        if (price == 0 && !ConfirmFree) throw new ParkingRule("Hãy xác nhận bãi miễn phí khi đặt đơn giá 0 đồng.");
        var hours = Availability.NormalizeHours(OpenHours);
        Availability.ProtectReservations(lot, hours, utc);
        lot.Name = Name.Trim();
        lot.Address = Address.Trim();
        lot.OpenHours = hours;
        lot.PricePerUnit = price;
        lot.GraceMinutes = grace;
        lot.UnitMinutes = unit;
        lot.MaxDailyPrice = MaxDailyPrice;
        lot.ExitWindowMinutes = exit;
    }
}
