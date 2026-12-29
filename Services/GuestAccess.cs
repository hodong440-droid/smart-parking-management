using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SmartParking.Models;

[assembly: InternalsVisibleTo("Rules")]

namespace SmartParking.Services;

public record Journey(int Meters, int Seconds, bool Demo, double Lat, double Lng)
{
    public const int MaxMeters = 5000;
    public const int MaxSeconds = 900;
    public int Minutes => Meters is >=0 and <=MaxMeters && Seconds is >=0 and <=MaxSeconds
        ? Math.Clamp((Seconds+59)/60+5,10,20) : 0;
}

public class RouteService(IHttpClientFactory clients,IWebHostEnvironment env,SmartParking.Data.AppDbContext db,SimulationGate simulation)
{
    public bool TestRoutes => env.IsDevelopment() && (
        (simulation.Enabled && simulation.Eligible(db)) ||
        (db.Database.GetDbConnection().Database is string name &&
         name == Environment.GetEnvironmentVariable("SP_TEST_DB") &&
         Regex.IsMatch(name, @"^SmartParking_Test_(P1|P23)_[A-F0-9]{8}\z")));

    public async Task<Journey> Estimate(ParkingLot lot,double? lat,double? lng,bool demo,CancellationToken ct)
    {
        if(lot.GateLatitude is not double y || lot.GateLongitude is not double x)
            throw new ParkingRule("Chưa có tọa độ cổng.");
        if(demo && TestRoutes && lot.DemoLocation)
        {
            // Same demonstration departure point for all three example lots.
            var (m,s)=lot.Id switch { 1=>(1200,720), 2=>(2400,420), 3=>(400,120), _=>(2700,720) };
            return new Journey(m,s,true,y,x);
        }
        if(demo) throw new ParkingRule("Cần vị trí xe để tính đường.");
        if(lat is not (>=-90 and <=90) || lng is not (>=-180 and <=180)) throw new ParkingRule("Cần vị trí xe.");
        if(lot.DemoLocation && !TestRoutes)
            throw new ParkingRule("Chưa xác minh vị trí cổng để đặt chỗ.");
        var url=FormattableString.Invariant($"https://router.project-osrm.org/route/v1/driving/{lng:F5},{lat:F5};{x:F5},{y:F5}?overview=false&radiuses=100;100");
        using var client = clients.CreateClient("driving");
        try
        {
            using var response = await RequestRoute(client, url, ct);
            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                throw new ParkingRule("Dịch vụ định tuyến đang bận. Hãy thử lại sau.");
            if (response.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized)
                throw new ParkingRule("Dịch vụ định tuyến từ chối yêu cầu. Bạn vẫn có thể xem giá và địa chỉ.");
            if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.BadRequest)
                throw new ParkingRule("Dịch vụ định tuyến tạm gián đoạn. Hãy thử lại sau.");
            return ParseRoute(await response.Content.ReadAsStringAsync(ct), y, x, response.IsSuccessStatusCode);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ParkingRule("Định tuyến quá thời gian chờ. Hãy thử lại.");
        }
        catch (HttpRequestException)
        {
            throw new ParkingRule("Mất kết nối dịch vụ định tuyến. Hãy thử lại.");
        }
    }

    // One shared public endpoint per application process. Cancel stale requests even in the queue.
    private static readonly SemaphoreSlim DrivingGate = new(1, 1);
    private static long nextStart;

    private static async Task<HttpResponseMessage> RequestRoute(HttpClient client, string url, CancellationToken ct)
    {
        if (!await DrivingGate.WaitAsync(TimeSpan.FromSeconds(8), ct))
            throw new ParkingRule("Có nhiều yêu cầu chỉ đường. Vui lòng thử lại sau.");
        try
        {
            var wait = nextStart - Environment.TickCount64;
            if (wait > 0) await Task.Delay((int)wait, ct);
            nextStart = Environment.TickCount64 + 1100;
            return await client.GetAsync(url, ct);
        }
        finally { DrivingGate.Release(); }
    }

    public static Journey ParseRoute(string body, double lat, double lng, bool success)
    {
        const string invalid = "Dữ liệu định tuyến không hợp lệ. Hãy thử lại.";
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            var code = root.GetProperty("code").GetString();
            if (code is "NoRoute" or "NoSegment")
                throw new ParkingRule("Không tìm thấy đường lái xe. Kiểm tra vị trí xe và cổng bãi.");
            if (!success || code != "Ok") throw new ParkingRule(invalid);
            var route = root.GetProperty("routes")[0];
            var meters = route.GetProperty("distance").GetDouble();
            var seconds = route.GetProperty("duration").GetDouble();
            if (!(meters is >= 0 and <= int.MaxValue && seconds is >= 0 and <= int.MaxValue))
                throw new ParkingRule(invalid);
            return new Journey((int)Math.Ceiling(meters), (int)Math.Ceiling(seconds), false, lat, lng);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException or FormatException)
        {
            throw new ParkingRule(invalid);
        }
    }
}

public interface IOtpSender
{
    Task<string?> Send(string phone,string otp);
}

public sealed class DemoOtpSender(IWebHostEnvironment env, IConfiguration config) : IOtpSender
{
    public bool Enabled => env.IsDevelopment() && config.GetValue("Otp:DemoEnabled", false);
    public Task<string?> Send(string phone,string otp) => Enabled
        ? Task.FromResult<string?>(otp) : throw new ParkingRule("Chưa cấu hình dịch vụ SMS.");
}

public sealed class GuestAccess(IMemoryCache cache, IOtpSender sender, IConfiguration config, IWebHostEnvironment env)
{
    public const int OtpMinutes = 3;
    public const int ResendSeconds = 30;
    public const int ViewMinutes = 10;
    private readonly object sync=new();
    internal Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;
    private sealed record Challenge(string Pin,string Scope,DateTime End)
    {
        public int Tries { get; set; }
    }
    public static string Phone(string? input)
    {
        var phone=Regex.Replace(input??"",@"[ .\-]","");
        if(phone.StartsWith("+84")) phone="0"+phone[3..];
        if(!Regex.IsMatch(phone,@"^0[35789][0-9]{8}\z")) throw new ParkingRule("Nhập đúng số di động Việt Nam.");
        return phone;
    }
    public string Key(string phone)
    {
        var key=config["Security:PhoneKey"] ?? (env.IsDevelopment() ? "local-demo-otp-only" : throw new ParkingRule("Chưa cấu hình khóa OTP."));
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(phone)));
    }
    public async Task<string?> Issue(string phone,string scope)
    {
        var pin=RandomNumberGenerator.GetInt32(100000,1000000).ToString();
        var key=Key(phone);
        var attempt = new object();
        lock(sync)
        {
            if(cache.TryGetValue("cool:"+key,out _) || cache.TryGetValue("sending:"+key,out _))
                throw new ParkingRule($"Vui lòng chờ {ResendSeconds} giây trước khi lấy mã mới.");
            cache.Set("sending:"+key,attempt,TimeSpan.FromSeconds(ResendSeconds));
        }
        string? result;
        try { result = await sender.Send(phone,pin); }
        catch
        {
            lock(sync)
                if(ReferenceEquals(cache.Get("sending:"+key),attempt)) cache.Remove("sending:"+key);
            throw;
        }
        lock(sync)
        {
            if(!ReferenceEquals(cache.Get("sending:"+key),attempt)) throw new ParkingRule("Yêu cầu đã hết hạn. Vui lòng lấy mã mới.");
            cache.Remove("sending:"+key);
            cache.Set("cool:"+key,true,TimeSpan.FromSeconds(ResendSeconds));
            cache.Set("otp:"+key,new Challenge(pin,scope,UtcNow().AddMinutes(OtpMinutes)),TimeSpan.FromMinutes(OtpMinutes));
        }
        return env.IsDevelopment() ? result : null;
    }
    // Short-lived capability held only by the verified page, never in a URL.
    public string Grant(long sessionId)
    {
        var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set("view:"+token,sessionId,TimeSpan.FromMinutes(ViewMinutes));
        return token;
    }
    public long AuthorizedSession(string? token)
    {
        if(token?.Length!=64 || !cache.TryGetValue<long>("view:"+token,out var id))
            throw new ParkingRule("Vui lòng xác minh lại bằng biển số và OTP.");
        return id;
    }
    public void Revoke(string? token)
    {
        if(token?.Length==64) cache.Remove("view:"+token);
    }

    // A lost HTTP response can be retried for the identical operation only.
    // This proof cannot authorize a new reservation or a fee lookup.
    public void RememberConfirmation(string phone,string scope,string pin)
    {
        var name="confirmed:"+Key(phone)+":"+scope;
        cache.Set(name,new Challenge(Key(scope+"/"+pin),scope,DateTime.UtcNow.AddMinutes(3)),TimeSpan.FromMinutes(3));
    }

    public bool IsReplay(string phone,string scope,string? pin)
    {
        if(pin?.Length!=6) return false;
        var name="confirmed:"+Key(phone)+":"+scope;
        lock(sync)
        {
            var proof=cache.Get<Challenge>(name);
            if(proof==null || proof.End<=UtcNow() || proof.Tries>=5) return false;
            if(CryptographicOperations.FixedTimeEquals(Convert.FromHexString(proof.Pin),Convert.FromHexString(Key(scope+"/"+pin))))return true;
            proof.Tries++;
            return false;
        }
    }

    public string Verify(string phone,string scope,string? pin)
    {
        if (!Regex.IsMatch(pin ?? "", @"^[0-9]{6}\z")) throw new ParkingRule("OTP phải gồm đúng 6 chữ số.");
        var key=Key(phone);
        lock(sync)
        {
            var c=cache.Get<Challenge>("otp:"+key);
            if(c==null || c.End<=UtcNow() || ++c.Tries>5 || c.Scope!=scope || c.Pin!=pin)
                throw new ParkingRule("OTP sai, quá số lần thử hoặc hết hạn. Vui lòng kiểm tra lại.");
            cache.Remove("otp:"+key);
            return key;
        }
    }
}
