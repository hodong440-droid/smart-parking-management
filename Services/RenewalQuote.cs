using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using SmartParking.Models;

namespace SmartParking.Services;

// The request ID is minted once with the quote. A retry must carry the same protected payload.
public sealed record RenewalQuote(Guid RequestId, int OwnerId, int LotId, int? PreviousPackageId,
    DateTime PreviousExpiry, int PackageId, string PackageName, decimal Price, int DurationDays,
    int Periods, DateTime IssuedAt, DateTime NewExpiry)
{
    public DateTime ValidUntil => PreviousExpiry > IssuedAt && PreviousExpiry < IssuedAt.AddMinutes(5)
        ? PreviousExpiry : IssuedAt.AddMinutes(5);

    public static RenewalQuote Create(ParkingLot lot, int ownerId, ServicePackage package, int periods, DateTime now)
    {
        if (periods is < 1 or > 24 || !package.IsActive || lot.OwnerId != ownerId ||
            package.Price < 0 || package.Price * periods > 9999999999999999.99m)
            throw new ParkingRule("Không thể báo giá cho bãi, gói hoặc số kỳ đã chọn.");
        var expiry = PricingService.CalculateRenewedExpiry(lot.ServicePlanExpiresAt, now, package.DurationDays, periods);
        return new(Guid.NewGuid(), ownerId, lot.Id, lot.ServicePackageId, lot.ServicePlanExpiresAt,
            package.PackageId, package.PackageName, package.Price, package.DurationDays, periods, now, expiry);
    }

    public void ValidateCurrent(ParkingLot lot, ServicePackage package, DateTime now)
    {
        if (now < IssuedAt || now >= ValidUntil)
            throw new ParkingRule("Báo giá đã hết hiệu lực. Vui lòng xem lại hạn mới trước khi xác nhận.");
        if (lot.Id != LotId || lot.OwnerId != OwnerId || lot.ServicePackageId != PreviousPackageId ||
            lot.ServicePlanExpiresAt != PreviousExpiry || package.PackageId != PackageId || !package.IsActive ||
            package.PackageName != PackageName || package.Price != Price || package.DurationDays != DurationDays ||
            PricingService.CalculateRenewedExpiry(PreviousExpiry, IssuedAt, DurationDays, Periods) != NewExpiry)
            throw new ParkingRule("Bãi, gói, giá hoặc hạn đã thay đổi. Vui lòng lấy báo giá mới.");
    }
}

public sealed class RenewalQuotes(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("SmartParking.RenewalQuote.v1");

    public string Protect(RenewalQuote quote) => protector.Protect(JsonSerializer.Serialize(quote));

    public RenewalQuote Read(string? token)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                var quote = JsonSerializer.Deserialize<RenewalQuote>(protector.Unprotect(token));
                if (quote != null) return quote;
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
            {
                // Never include the raw quote in a user-facing error.
            }
        }
        throw new ParkingRule("Thiếu báo giá hợp lệ. Hãy tải lại trang và chọn gói.");
    }
}
