using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Controllers;

[ApiController]
[Route("api")]
public class ApiController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PricingService _pricing;
    private readonly IConfiguration _config;
    private readonly GuestAccess access;
    private string? GrantToken => Request.Headers["X-Parking-Access"].FirstOrDefault();

    public ApiController(AppDbContext context, PricingService pricing, IConfiguration config, GuestAccess guestAccess)
    {
        _context = context;
        _pricing = pricing;
        _config = config;
        access = guestAccess;
    }

    private bool IsValidGateKey()
    {
        var expected = _config["Security:GateApiKey"];
        if (string.IsNullOrWhiteSpace(expected)) return false;
        return Request.Headers.TryGetValue("X-Api-Key", out var actual) && actual == expected;
    }

    public record GateRequest(string LicensePlate,int ParkingLotId,string? BookingCode=null,string? EntryImageUrl=null,string? ExitImageUrl=null,string? Phone=null,string? OcrPlate=null,string? Reason=null,
        Guid? RequestId=null,int? Confidence=null,bool Verified=false)
    {
        public ParkingOperations.Confirmation Confirmation() => new(null,OcrPlate,Reason,RequestId,Confidence,Verified);
    }
    [IgnoreAntiforgeryToken]
    [HttpPost("gate/check-in")]
    public async Task<IActionResult> GateCheckIn([FromBody] GateRequest req,[FromServices] ParkingOperations ops)
    {
        if(!IsValidGateKey()) return Unauthorized();
        Guid? code = null;
        if (!string.IsNullOrWhiteSpace(req.BookingCode))
            code = Guid.TryParse(req.BookingCode.Trim(), out var parsed) ? parsed : throw new ParkingRule("Mã đặt chỗ không đúng.");
        var s=await ops.Enter(req.ParkingLotId,req.LicensePlate,code,req.Confirmation(),req.EntryImageUrl,phone:req.Phone);
        return Ok(new {sessionId=s.Id,s.VehicleCode,s.ParkingLotId,plate=s.LicensePlateNormalized,s.CheckInAt,s.Status,slot=s.Slot?.SlotCode});
    }

    [IgnoreAntiforgeryToken]
    [HttpPost("gate/check-out")]
    public async Task<IActionResult> GateCheckOut([FromBody] GateRequest req,[FromServices] ParkingOperations ops)
    {
        if(!IsValidGateKey()) return Unauthorized();
        var s=await ops.Exit(req.ParkingLotId,req.LicensePlate,req.Confirmation());
        return Ok(new {openGate=true,sessionId=s.Id});
    }
    public record LookupForm(string? Plate, string? Phone, string? Pin);

    [HttpPost("public/otp"), ValidateAntiForgeryToken, EnableRateLimiting("PublicLookup")]
    public async Task<IActionResult> Otp([FromBody] LookupForm input)
    {
        var phone=GuestAccess.Phone(input.Phone);
        var plate=ParkingOperations.Plate(input.Plate);
        // Do not check occupancy before OTP verification.
        var demoPin=await access.Issue(phone,"lookup/"+plate);
        return Ok(new {demoPin});
    }

    [HttpPost("public/verify"), ValidateAntiForgeryToken, EnableRateLimiting("PublicLookup")]
    public async Task<IActionResult> Verify([FromBody] LookupForm input)
    {
        const string error="Không thể xác minh. Kiểm tra biển số, SĐT và OTP hoặc liên hệ nhân viên tại cổng.";
        var plate=ParkingOperations.Plate(input.Plate);
        string key;
        try { key=access.Verify(GuestAccess.Phone(input.Phone),"lookup/"+plate,input.Pin); }
        catch(ParkingRule) { return BadRequest(new {message=error}); }
        var id=await _context.ParkingSessions.AsNoTracking()
            .Where(x=>x.LicensePlateNormalized==plate && x.PhoneKey==key &&
                (x.Status==SessionStatuses.Parking || x.Status==SessionStatuses.Paid))
            .Select(x=>(long?)x.Id).SingleOrDefaultAsync();
        if(id==null) return BadRequest(new {message=error});
        return Ok(new {grant=access.Grant(id.Value)});
    }

    [HttpPost("public/close"), ValidateAntiForgeryToken]
    public IActionResult Close()
    {
        access.Revoke(GrantToken);
        return Ok(new {success=true});
    }

    [HttpPost("public/lookup"), ValidateAntiForgeryToken, EnableRateLimiting("PublicLookup")]
    public async Task<IActionResult> Lookup()
    {
        var id=access.AuthorizedSession(GrantToken);
        var s=await _context.ParkingSessions.AsNoTracking().Include(x=>x.ParkingLot).Include(x=>x.Slot)
            .SingleOrDefaultAsync(x=>x.Id==id && (x.Status==SessionStatuses.Parking || x.Status==SessionStatuses.Paid));
        if(s==null) return NotFound(new {message="Lượt gửi không còn hiệu lực."});
        var lot=s.ParkingLot!;
        var now=DateTime.Now;
        var fee=_pricing.Describe(s,lot,now);
        var withinExitWindow=_pricing.IsWithinExitWindow(s,lot,now);
        var due=withinExitWindow ? 0m : fee.RemainingDue;
        var exitUntil=withinExitWindow ? s.PaidAt?.AddMinutes(fee.ExitWindowMinutes) : null;
        var depositCredit=await _context.Reservations.Where(r=>r.SessionId==s.Id).Select(r=>(decimal?)r.DepositCredit).SingleOrDefaultAsync() ?? 0m;
        return Ok(new {depositCredit,exitUntil,lot.OutdoorSingleLevel,lotName=lot.Name,lot.Address,lotStatus=lot.Status,lotSuspended=lot.Status==ParkingLotStatuses.Suspended,minutes=(int)Math.Max(0,Math.Ceiling((now-s.CheckInAt).TotalMinutes)),s.ParkingLotId,slotId=lot.UsesMap?s.SlotId:null,slot=lot.UsesMap?s.Slot?.SlotCode:null,floor=lot.UsesMap?s.Slot?.Floor:null,plate=s.LicensePlateNormalized,s.Status,s.CheckInAt,s.AmountPaid,amountDue=due,totalFee=fee.TotalFee,pricingVersion=fee.PricingVersion,pricePerUnit=fee.PricePerUnit,unitMinutes=fee.UnitMinutes,graceMinutes=fee.GraceMinutes,maxDailyPrice=fee.MaxDailyPrice,exitWindowMinutes=fee.ExitWindowMinutes});
    }

    [HttpPost("payments/quote"), ValidateAntiForgeryToken, EnableRateLimiting("PublicLookup")]
    public async Task<IActionResult> Quote([FromServices] ParkingOperations ops)
    {
        var id=access.AuthorizedSession(GrantToken);
        var tx=await ops.Write(async () =>
        {
            var s=await _context.ParkingSessions.Include(x=>x.ParkingLot).Include(x=>x.Transactions)
                .SingleOrDefaultAsync(x=>x.Id==id) ?? throw new ParkingRule("Lượt gửi không còn hiệu lực.");
            var now=DateTime.Now;
            var due=_pricing.CalculateRemainingDue(s,s.ParkingLot!,now);
            if(s.Status is not (SessionStatuses.Parking or SessionStatuses.Paid) || due<=0 || _pricing.IsWithinExitWindow(s,s.ParkingLot!,now))
                throw new ParkingRule("Không có khoản phải thu.");
            var pending=s.Transactions.Where(t=>t.Status==PaymentStatuses.Pending).ToList();
            var same=pending.FirstOrDefault(t=>t.Amount==due && t.CreatedAt.AddMinutes(PricingService.QuoteMinutes)>now);
            if(same!=null && s.QuoteExpiresAt>now) return same;
            foreach(var old in pending) old.Status=PaymentStatuses.Failed;
            s.QuotedAmount=due;
            s.QuoteExpiresAt=now.AddMinutes(PricingService.QuoteMinutes);
            s.AmountDue=due;
            var payment=new PaymentTransaction{Session=s,Method="ONLINE",IsSimulated=true,Amount=due,CreatedAt=now,PaymentRef="PAY-"+Guid.NewGuid().ToString("N")};
            _context.PaymentTransactions.Add(payment);
            return payment;
        });
        return Ok(new {tx.PaymentRef,tx.Amount,until=tx.CreatedAt.AddMinutes(PricingService.QuoteMinutes)});
    }

    public record PaymentWebhookRequest(string PaymentRef, decimal Amount);

    [IgnoreAntiforgeryToken]
    [HttpPost("payments/webhook")]
    public async Task<IActionResult> PaymentWebhook([FromBody] PaymentWebhookRequest req,[FromServices] ParkingOperations ops)
    {
        var secret=_config["Security:WebhookSecret"];
        if(string.IsNullOrWhiteSpace(secret) || Request.Headers["X-Webhook-Secret"]!=secret) return Unauthorized();
        return await Settle(ops,req.PaymentRef,null,req.Amount);
    }

    [HttpPost("payments/demo"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Demo([FromForm] string paymentRef,[FromServices] IWebHostEnvironment env,[FromServices] ParkingOperations ops)
    {
        if(!env.IsDevelopment()) return NotFound();
        return await Settle(ops,paymentRef,access.AuthorizedSession(GrantToken),null);
    }

    private async Task<IActionResult> Settle(ParkingOperations ops,string reference,long? sessionId,decimal? amount)
    {
        await ops.Write(async () =>
        {
            var tx=await _context.PaymentTransactions.Include(p=>p.Session).SingleOrDefaultAsync(p=>p.PaymentRef==reference);
            if(tx?.Session is not { } s || (sessionId.HasValue && (s.Id!=sessionId || s.Status is not (SessionStatuses.Parking or SessionStatuses.Paid))) || (amount.HasValue && tx.Amount!=amount))
                throw new ParkingRule("Giao dịch không khớp.");
            if(tx.Status==PaymentStatuses.Completed) return false;
            var now=DateTime.Now;
            if(tx.Status!=PaymentStatuses.Pending || s.Status is not (SessionStatuses.Parking or SessionStatuses.Paid)
                || s.QuotedAmount!=tx.Amount || !(s.QuoteExpiresAt>now) || tx.CreatedAt.AddMinutes(PricingService.QuoteMinutes)<=now)
                throw new ParkingRule("Báo giá đã hết hiệu lực. Vui lòng kiểm tra lại.");
            tx.Status=PaymentStatuses.Completed;
            tx.IsSimulated=sessionId.HasValue;
            tx.PaidAt=s.PaidAt=s.UpdatedAt=now;
            s.AmountPaid+=tx.Amount;
            s.Status=SessionStatuses.Paid;
            s.AmountDue=0;
            s.QuotedAmount=null;
            s.QuoteExpiresAt=null;
            return true;
        });
        return Ok(new {success=true});
    }
}
