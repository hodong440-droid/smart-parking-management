using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace SmartParking.Services;

public sealed class SmsOtpSender(IConfiguration config, IHttpClientFactory clients,
    ILogger<SmsOtpSender> log, IHttpContextAccessor context) : IOtpSender
{
    public const string ClientName = "otp-gateway";
    public static bool Configured(IConfiguration config) =>
        Uri.TryCreate(config["Otp:Endpoint"], UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
        uri.Query.Length == 0 && uri.Fragment.Length == 0 &&
        !string.IsNullOrWhiteSpace(config["Otp:Token"]) &&
        AuthenticationHeaderValue.TryParse("Bearer " + config["Otp:Token"], out _);

    public async Task<string?> Send(string phone, string otp)
    {
        if (!Configured(config)) throw new ParkingRule("Dịch vụ gửi mã chưa sẵn sàng.");
        using var request = new HttpRequestMessage(HttpMethod.Post, config["Otp:Endpoint"]);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Otp:Token"]);
        request.Content = JsonContent.Create(new { phone = "+84" + phone[1..], otp, expiresInSeconds = GuestAccess.OtpMinutes * 60 });
        using var client = clients.CreateClient(ClientName);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (response.IsSuccessStatusCode) return null;
            log.LogWarning("SMS refused HTTP {StatusCode}, request {RequestId}", (int)response.StatusCode, context.HttpContext?.TraceIdentifier);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            log.LogWarning("SMS unavailable {Kind}, request {RequestId}", ex.GetType().Name, context.HttpContext?.TraceIdentifier);
        }
        throw new ParkingRule("Chưa gửi được mã SMS. Vui lòng thử lại sau.");
    }
}
