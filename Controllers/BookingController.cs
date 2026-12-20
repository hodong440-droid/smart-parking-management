using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;
using QRCoder;

namespace SmartParking.Controllers;

[ApiController, Route("Booking/[action]"), AutoValidateAntiforgeryToken, EnableRateLimiting("PublicLookup")]
public class BookingController(AppDbContext db, ParkingOperations ops, RouteService routes, GuestAccess access) : Controller
{
    public record Form(int LotId,string? Plate,string? Phone,string? Pin, bool Demo,double? Lat,double? Lng,int Minutes,bool Recover,Guid RequestId,string? Revision=null,bool CheckOnly=false);
    private static string Scope(Form f) => f.Recover ? "recover" : $"hold/{f.LotId}/{ParkingOperations.Plate(f.Plate)}/{f.RequestId}";
    private async Task<IActionResult> Run(Func<Task<object>> fn)
    {
        try { return Json(await fn()); }
        catch(ParkingRule ex) { return BadRequest(new {message=ex.Message,code=ex.Code}); }
        catch(DbUpdateException) { return Conflict(new {message="Suất vừa thay đổi. Hãy kiểm tra lại mã và số chỗ."}); }
    }

    [HttpPost, EnableRateLimiting("RouteEstimate")]
    public Task<IActionResult> Estimate([FromBody] Form f) => Run(async () =>
    {
        var lot=await db.ParkingLots.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==f.LotId && p.Status==ParkingLotStatuses.Approved)
            ?? throw new ParkingRule("Bãi chưa hoạt động.");
        var trip=await routes.Estimate(lot,f.Lat,f.Lng,f.Demo,HttpContext.RequestAborted);
        return new {trip.Meters,trip.Seconds,trip.Minutes,trip.Demo,open=Availability.Open(lot.OpenHours,DateTime.Now,trip.Minutes)};
    });

    [HttpPost]
    public Task<IActionResult> Otp([FromBody] Form f) => Run(async () =>
    {
        var phone=GuestAccess.Phone(f.Phone);
        var demoPin=await access.Issue(phone,Scope(f));
        return new {demoPin};
    });

    // Bounded lock striping avoids two copies of the same request racing OTP consumption.
    private static readonly SemaphoreSlim[] ConfirmationLocks =
        Enumerable.Range(0,64).Select(_=>new SemaphoreSlim(1,1)).ToArray();

    [HttpPost]
    public async Task<IActionResult> Confirm([FromBody] Form f)
    {
        if(f.Recover) return await ConfirmOnce(f);
        var gate=ConfirmationLocks[f.RequestId.GetHashCode() & 63];
        await gate.WaitAsync(HttpContext.RequestAborted);
        try { return await ConfirmOnce(f); }
        finally { gate.Release(); }
    }

    private Task<IActionResult> ConfirmOnce(Form f) => Run(async () =>
    {
        var phone=GuestAccess.Phone(f.Phone);
        if (f.Recover)
        {
            var key=access.Verify(phone,Scope(f),f.Pin);
            var existing=await db.Reservations.Include(r=>r.ParkingLot)
                .Where(r=>r.PhoneKey==key && (r.Status==Reservation.Held && r.ExpiresUtc>DateTime.UtcNow ||
                    r.Status==Reservation.Arrived))
                .OrderByDescending(r=>r.Id).Take(10).ToListAsync();
            if(existing.Count==0) throw new ParkingRule("Không có suất đang giữ. Nếu đã vào bãi, hãy dùng Tra phí và thanh toán.");
            return existing.Select(Receipt);
        }
        if(f.RequestId==Guid.Empty) throw new ParkingRule("Thiếu mã yêu cầu.");
        var plate=ParkingOperations.Plate(f.Plate);
        var replay=await db.Reservations.Include(r=>r.ParkingLot).FirstOrDefaultAsync(r=>r.RequestId==f.RequestId);
        if(replay!=null)
        {
            if(replay.PhoneKey!=access.Key(phone) || replay.Plate!=plate || replay.ParkingLotId!=f.LotId || !replay.Active(DateTime.UtcNow))
                throw new ParkingRule("Yêu cầu đã kết thúc. Vui lòng tìm lại mã.");
            // A retried request must also prove the original OTP confirmation.
            if(!access.IsReplay(phone,Scope(f),f.Pin))
                throw new ParkingRule("Vui lòng dùng Suất đã đặt và xác minh OTP mới.");
            return new[]{Receipt(replay)};
        }
        if(f.CheckOnly)
            throw new ParkingRule("Chưa tìm thấy kết quả. Hãy kiểm tra Suất đã đặt bằng OTP mới.");
        var verified=access.Verify(phone,Scope(f),f.Pin);
        var lot=await db.ParkingLots.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==f.LotId && p.Status==ParkingLotStatuses.Approved)
            ?? throw ParkingRule.LotUnavailable("Bãi đã tạm ngừng nhận xe.");
        var trip=await routes.Estimate(lot,f.Lat,f.Lng,f.Demo,HttpContext.RequestAborted);
        var hold=await ops.Reserve(f.LotId,plate,verified,trip,f.Minutes,f.RequestId,f.Revision);
        access.RememberConfirmation(phone,Scope(f),f.Pin!);
        return new[]{Receipt(hold)};
    });

    [HttpPost]
    public Task<IActionResult> Cancel([FromForm] Guid code) => Run(async () => await ops.Write<object>(async () =>
    {
        var r=await db.Reservations.SingleOrDefaultAsync(x=>x.Code==code);
        if(r==null || r.Status is Reservation.Arrived or Reservation.Used) throw new ParkingRule("Không thể hủy. Hãy liên hệ nhân viên.");
        if(r.Status==Reservation.Held)
        {
            r.Status=Reservation.Cancelled;
            r.ResolutionReason ??= "Khách chủ động hủy suất";
            r.ResolvedUtc ??= DateTime.UtcNow;
            var inc = await db.Incidents.FirstOrDefaultAsync(i => i.ParkingLotId == r.ParkingLotId &&
                i.TargetType == "Reservation" && i.TargetId == r.Id &&
                (i.Status == IncidentStatuses.Open || i.Status == IncidentStatuses.InProgress));
            if (inc != null)
            {
                inc.Status = IncidentStatuses.Resolved;
                inc.Resolution = IncidentResolutions.CancelHold;
                inc.Conclusion = "Khách tự hủy suất giữ";
                inc.ResolvedUtc = inc.UpdatedUtc = DateTime.UtcNow;
            }
        }
        return new {message="Suất không còn hiệu lực."};
    }));

    private static object Receipt(Reservation r)
    {
        var code=r.Code.ToString("N");
        var suspended = r.ParkingLot.Status == ParkingLotStatuses.Suspended;
        return new {code, qr=Qr(code),lot=r.ParkingLot.Name,lotStatus=r.ParkingLot.Status,
            suspended,lotReason=suspended ? r.ParkingLot.StatusReason : null,
            r.Plate,r.Status,
            expires=DateTime.SpecifyKind(r.ExpiresUtc,DateTimeKind.Utc), r.IsDemo};
    }

    public static string Qr(string text)
    {
        using var qr=QRCodeGenerator.GenerateQrCode(text,QRCodeGenerator.ECCLevel.M);
        using var image=new PngByteQRCode(qr);
        return "data:image/png;base64,"+Convert.ToBase64String(image.GetGraphic(6));
    }
}
