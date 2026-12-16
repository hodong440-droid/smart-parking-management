using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using SmartParking.Models;

namespace SmartParking.Services;

public record Journey(int Meters, int Seconds, bool Demo, double Lat, double Lng)
{
    public int Minutes => Meters is >=0 and <=5000 && Seconds is >=0 and <=900
        ? Math.Clamp((Seconds+59)/60+5,10,20) : 0;
}

public class RouteService(IHttpClientFactory clients,IWebHostEnvironment env)
{
    public async Task<Journey> Estimate(ParkingLot lot,double? lat,double? lng,bool demo,CancellationToken ct)
    {
        if(lot.GateLatitude is not double y || lot.GateLongitude is not double x)
            throw new ParkingRule("Chưa có tọa độ cổng.");
        if(demo && env.IsDevelopment() && lot.DemoLocation)
        {
            // Same demonstration departure point for all three example lots.
            var (m,s)=lot.Id switch { 1=>(1200,720), 2=>(2400,420), 3=>(400,120), _=>(2700,720) };
            return new Journey(m,s,true,y,x);
        }
        if(demo) throw new ParkingRule("Chỉ dùng lộ trình mẫu với cổng mẫu.");
        if(lat is not (>=-90 and <=90) || lng is not (>=-180 and <=180)) throw new ParkingRule("Cần vị trí xe.");
        if(lot.DemoLocation && !env.IsDevelopment())
            throw new ParkingRule("Cổng mẫu chưa được xác minh để đặt chỗ.");
        var url=FormattableString.Invariant($"https://router.project-osrm.org/route/v1/driving/{lng:F5},{lat:F5};{x:F5},{y:F5}?overview=false&radiuses=100;100");
        try
        {
            using var response=await clients.CreateClient("driving").GetAsync(url,ct);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if(!response.IsSuccessStatusCode || !json.RootElement.TryGetProperty("routes",out var routes) || routes.GetArrayLength()==0)
                throw new ParkingRule("Không tìm thấy đường lái xe từ vị trí hiện tại tới cổng bãi.");
            var route=routes[0];
            return new Journey((int)Math.Ceiling(route.GetProperty("distance").GetDouble()),
                (int)Math.Ceiling(route.GetProperty("duration").GetDouble()),false,y,x);
        }
        catch(ParkingRule) { throw; }
        catch(Exception ex) when(ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new ParkingRule("Chưa tính được đường lái xe. Kiểm tra kết nối mạng và thử lại.");
        }
    }
}

public interface IOtpSender
{
    Task<string?> Send(string phone,string otp);
}

public sealed class DemoOtpSender(IWebHostEnvironment env) : IOtpSender
{
    public Task<string?> Send(string phone,string otp) => env.IsDevelopment()
        ? Task.FromResult<string?>(otp) : throw new ParkingRule("Chưa cấu hình dịch vụ SMS.");
}

public sealed class GuestAccess(IMemoryCache cache, IOtpSender sender, IConfiguration config, IWebHostEnvironment env)
{
    private readonly object sync=new();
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
        lock(sync)
        {
            if(cache.TryGetValue("cool:"+key,out _)) throw new ParkingRule("Vui lòng chờ 30 giây trước khi lấy mã mới.");
            cache.Set("cool:"+key,true,TimeSpan.FromSeconds(30));
            cache.Set("otp:"+key,new Challenge(pin,scope,DateTime.UtcNow.AddMinutes(3)),TimeSpan.FromMinutes(3));
        }
        return await sender.Send(phone,pin);
    }
    // Short-lived capability held only by the verified page, never in a URL.
    public string Grant(long sessionId)
    {
        var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set("view:"+token,sessionId,TimeSpan.FromMinutes(10));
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
            if(proof==null || proof.End<=DateTime.UtcNow || proof.Tries>=5) return false;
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
            if(c==null || c.End<=DateTime.UtcNow || ++c.Tries>5 || c.Scope!=scope || c.Pin!=pin)
                throw new ParkingRule("OTP sai, quá số lần thử hoặc hết hạn. Vui lòng kiểm tra lại.");
            cache.Remove("otp:"+key);
            return key;
        }
    }
}
