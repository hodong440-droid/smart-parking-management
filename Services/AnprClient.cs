using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartParking.Services;

/// <summary>
/// Marker metadata indicating an endpoint accepts only bounded raw image streams (PNG/JPEG/WebP)
/// with header-based antiforgery validation before MVC/antiforgery can call ReadFormAsync().
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RawImageStreamOnlyAttribute : Attribute;

/// <summary>
/// Marker metadata capping total multipart/batch request size BEFORE form parsing or disk spooling.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SlotBatchUploadLimitAttribute(long maxBytes) : Attribute
{
    public long MaxBytes { get; } = maxBytes;
}

public sealed record AnprBoxDto(
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y,
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("plate")] string Plate,
    [property: JsonPropertyName("detectConfidence")] double DetectConfidence,
    [property: JsonPropertyName("ocrConfidence")] double OcrConfidence,
    [property: JsonPropertyName("source")] string Source);

public sealed record AnprRecognitionDto(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("plate")] string Plate,
    [property: JsonPropertyName("rawText")] string RawText,
    [property: JsonPropertyName("confidence")] int? Confidence,
    [property: JsonPropertyName("detectConfidence")] double? DetectConfidence,
    [property: JsonPropertyName("ocrConfidence")] double? OcrConfidence,
    [property: JsonPropertyName("engine")] string Engine,
    [property: JsonPropertyName("latencyMs")] double LatencyMs,
    [property: JsonPropertyName("boxes")] IReadOnlyList<AnprBoxDto> Boxes);

public sealed class AnprProxyResult
{
    public bool Available { get; init; }
    public int HttpStatus { get; init; }
    public string? ErrorMessage { get; init; }
    public AnprRecognitionDto? Data { get; init; }

    public static AnprProxyResult Fallback(string message, int status = StatusCodes.Status503ServiceUnavailable) =>
        new() { Available = false, HttpStatus = status, ErrorMessage = message };

    public static AnprProxyResult Reject(string message, int status) =>
        new() { Available = false, HttpStatus = status, ErrorMessage = message };

    public static AnprProxyResult Ok(AnprRecognitionDto data) =>
        new() { Available = true, HttpStatus = StatusCodes.Status200OK, Data = data };
}

public sealed class AnprClient
{
    public const string HttpClientName = "anpr-loopback";
    // Python slot compute cap is 45s; reserve time for its bounded admission and transport.
    public static readonly TimeSpan SlotBatchTimeout = TimeSpan.FromSeconds(55);
    private const string ReadEndpointPath = "/v1/anpr/read";
    private const string ConfirmSlotsEndpointPath = "/v1/slots/confirm";

    private readonly IHttpClientFactory _httpFactory;
    private readonly Uri _endpointUri;
    private readonly Uri _confirmSlotsUri;

    public bool Enabled { get; }
    public int MaxUploadBytes { get; }
    public TimeSpan Timeout { get; }

    public AnprClient(IConfiguration configuration, IHttpClientFactory httpFactory)
    {
        _httpFactory = httpFactory;
        Enabled = configuration.GetValue("Anpr:Enabled", false);
        var rawBase = configuration["Anpr:BaseUrl"];
        var baseUri = ValidateLoopbackBaseUrl(string.IsNullOrWhiteSpace(rawBase) ? "http://127.0.0.1:8001" : rawBase);
        _endpointUri = new Uri(baseUri, ReadEndpointPath);
        _confirmSlotsUri = new Uri(baseUri, ConfirmSlotsEndpointPath);

        var maxBytes = configuration.GetValue("Anpr:MaxUploadBytes", 4 * 1024 * 1024);
        MaxUploadBytes = Math.Clamp(maxBytes, 64 * 1024, 8 * 1024 * 1024);

        var timeoutMs = configuration.GetValue("Anpr:TimeoutMs", 5000);
        Timeout = TimeSpan.FromMilliseconds(Math.Clamp(timeoutMs, 300, 15000));
    }

    /// <summary>
    /// Enforces strict loopback-only URL to eliminate SSRF vectors (blocks private LAN, metadata IPs, and external hosts).
    /// </summary>
    public static Uri ValidateLoopbackBaseUrl(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl) ||
            !Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
        {
            throw new InvalidOperationException("Cấu hình Anpr:BaseUrl không hợp lệ.");
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Anpr:BaseUrl chỉ chấp nhận giao thức http hoặc https trên loopback.");

        if (!uri.IsLoopback || !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            uri.AbsolutePath is not ("/" or ""))
        {
            throw new InvalidOperationException("Anpr:BaseUrl bắt buộc là địa chỉ loopback cố định (127.0.0.1 hoặc localhost) không kèm đường dẫn/tham số.");
        }

        return new Uri($"{uri.Scheme}://{uri.Authority}/");
    }

    public static string? DetectImageMediaType(ReadOnlySpan<byte> data)
    {
        if (data.Length < 12) return null;
        if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
            data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
            return "image/png";
        if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return "image/jpeg";
        if (data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F' &&
            data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P')
            return "image/webp";
        return null;
    }

    public async Task<AnprProxyResult> RecognizeAsync(byte[] imageBytes, CancellationToken cancellationToken)
    {
        if (!Enabled)
            return AnprProxyResult.Fallback("Dịch vụ ANPR nâng cao đang tắt theo cấu hình.");

        if (imageBytes.Length == 0)
            return AnprProxyResult.Reject("Tệp ảnh trống.", StatusCodes.Status400BadRequest);

        if (imageBytes.Length > MaxUploadBytes)
            return AnprProxyResult.Reject($"Ảnh vượt giới hạn {MaxUploadBytes / (1024 * 1024)} MB.", StatusCodes.Status413PayloadTooLarge);

        var mediaType = DetectImageMediaType(imageBytes);
        if (mediaType == null)
            return AnprProxyResult.Reject("Chỉ chấp nhận ảnh PNG, JPEG hoặc WebP hợp lệ.", StatusCodes.Status415UnsupportedMediaType);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(Timeout);

        try
        {
            var client = _httpFactory.CreateClient(HttpClientName);
            using var fileContent = new ByteArrayContent(imageBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
            fileContent.Headers.ContentLength = imageBytes.Length;

            using var request = new HttpRequestMessage(HttpMethod.Post, _endpointUri) { Content = fileContent };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

            if ((int)response.StatusCode is StatusCodes.Status400BadRequest or StatusCodes.Status413PayloadTooLarge or StatusCodes.Status415UnsupportedMediaType)
            {
                return AnprProxyResult.Reject("Tệp khung hình gửi nhận diện không hợp lệ.", (int)response.StatusCode);
            }

            if (!response.IsSuccessStatusCode)
            {
                return AnprProxyResult.Fallback("Dịch vụ nhận diện Python tạm thời không sẵn sàng.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
            return ParseRecognition(doc.RootElement);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AnprProxyResult.Fallback("Dịch vụ nhận diện Python quá thời gian phản hồi.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return AnprProxyResult.Fallback("Mất kết nối với dịch vụ nhận diện. Hãy thử lại hoặc nhập biển số.");
        }
        catch (JsonException)
        {
            return InvalidRecognition();
        }
    }

    private static AnprProxyResult InvalidRecognition() =>
        AnprProxyResult.Fallback("Phản hồi nhận diện không hợp lệ. Hãy thử lại hoặc nhập biển số.");

    private static AnprProxyResult ParseRecognition(JsonElement root)
    {
        try
        {
            var rawStatus = root.TryGetProperty("status", out var sProp) ? sProp.GetString() ?? "none" : "none";
            var status = rawStatus is "ok" or "none" or "multiple" or "low_confidence" ? rawStatus : "none";
            var rawPlate = root.TryGetProperty("plate", out var pProp) ? pProp.GetString() ?? "" : "";
            var validPlate = "";
            if (status == "ok" && string.IsNullOrWhiteSpace(rawPlate)) status = "none";
            if (status == "ok")
            {
                try
                {
                    validPlate = ParkingOperations.Plate(rawPlate);
                }
                catch (ParkingRule)
                {
                    status = "none";
                    validPlate = "";
                }
            }

            var rawText = root.TryGetProperty("raw_text", out var rtProp) ? rtProp.GetString() ?? "" : "";
            int? conf = root.TryGetProperty("confidence", out var cProp) && cProp.ValueKind == JsonValueKind.Number && cProp.TryGetInt32(out var ci)
                && ci is >= 0 and <= 100 ? ci
                : null;
            double? detConf = root.TryGetProperty("detect_confidence", out var dcProp) && dcProp.ValueKind == JsonValueKind.Number && dcProp.TryGetDouble(out var dcd)
                ? Math.Clamp(dcd, 0.0, 1.0)
                : null;
            double? ocrConf = root.TryGetProperty("ocr_confidence", out var ocProp) && ocProp.ValueKind == JsonValueKind.Number && ocProp.TryGetDouble(out var ocd)
                ? Math.Clamp(ocd, 0.0, 1.0)
                : null;
            var engine = root.TryGetProperty("engine", out var eProp) && !string.IsNullOrWhiteSpace(eProp.GetString())
                ? eProp.GetString()!
                : "paddleocr";
            var latencyMs = root.TryGetProperty("latency_ms", out var lProp) && lProp.ValueKind == JsonValueKind.Number && lProp.TryGetDouble(out var ld)
                ? Math.Max(0, ld)
                : 0.0;

            var boxes = new List<AnprBoxDto>();
            if (root.TryGetProperty("boxes", out var bArr) && bArr.ValueKind != JsonValueKind.Null)
            {
                foreach (var item in bArr.EnumerateArray())
                {
                    var bx = item.TryGetProperty("x", out var xp) && xp.TryGetInt32(out var xv) ? Math.Max(0, xv) : 0;
                    var by = item.TryGetProperty("y", out var yp) && yp.TryGetInt32(out var yv) ? Math.Max(0, yv) : 0;
                    var bw = item.TryGetProperty("width", out var wp) && wp.TryGetInt32(out var wv) ? Math.Max(0, wv) : 0;
                    var bh = item.TryGetProperty("height", out var hp) && hp.TryGetInt32(out var hv) ? Math.Max(0, hv) : 0;
                    var bp = item.TryGetProperty("plate", out var bpp) ? bpp.GetString() ?? "" : "";
                    var bdc = item.TryGetProperty("detect_confidence", out var bdcp) && bdcp.TryGetDouble(out var bdcv) ? bdcv : 0.0;
                    var boc = item.TryGetProperty("ocr_confidence", out var bocp) && bocp.TryGetDouble(out var bocv) ? bocv : 0.0;
                    var bsrc = item.TryGetProperty("source", out var bsp) ? bsp.GetString() ?? "" : "";
                    if (!double.IsFinite(bdc) || !double.IsFinite(boc)) return InvalidRecognition();
                    if (bw > 0 && bh > 0)
                        boxes.Add(new AnprBoxDto(bx, by, bw, bh, bp, bdc, boc, bsrc));
                }
            }

            if (!double.IsFinite(latencyMs)) return InvalidRecognition();
            return AnprProxyResult.Ok(new AnprRecognitionDto(
                status, validPlate, rawText, conf, detConf, ocrConf, engine, latencyMs, boxes));
        }
        catch (InvalidOperationException)
        {
            // JsonElement throws when a field has the wrong JSON type.
            return InvalidRecognition();
        }
    }

    public sealed record SlotRoiInput(
        [property: JsonPropertyName("slot_id")] long SlotId,
        [property: JsonPropertyName("slot_code")] string SlotCode,
        [property: JsonPropertyName("x")] double X,
        [property: JsonPropertyName("y")] double Y,
        [property: JsonPropertyName("width")] double Width,
        [property: JsonPropertyName("height")] double Height);

    public sealed record SlotConfirmItemDto(
        [property: JsonPropertyName("slot_id")] long SlotId,
        [property: JsonPropertyName("slot_code")] string SlotCode,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("plate")] string Plate,
        [property: JsonPropertyName("confidence")] double Confidence,
        [property: JsonPropertyName("stable_frames")] int StableFrames,
        [property: JsonPropertyName("evidence_frame_index")] int EvidenceFrameIndex,
        [property: JsonPropertyName("frames_checked")] int FramesChecked);

    public sealed record SlotConfirmResponseDto(
        [property: JsonPropertyName("engine")] string Engine,
        [property: JsonPropertyName("source_mode")] string? SourceMode,
        [property: JsonPropertyName("frames_count")] int FramesCount,
        [property: JsonPropertyName("min_stable_frames")] int MinStableFrames,
        [property: JsonPropertyName("latency_ms")] double LatencyMs,
        [property: JsonPropertyName("slots")] IReadOnlyList<SlotConfirmItemDto> Slots);

    public async Task<(bool Ok, string? Error, SlotConfirmResponseDto? Data)> ConfirmSlotsAsync(
        IReadOnlyList<string> framesBase64,
        IReadOnlyList<SlotRoiInput> rois,
        int minStableFrames = 3,
        double minConfidence = 0.55,
        CancellationToken cancellationToken = default)
    {
        if (!Enabled)
            return (false, "Dịch vụ ANPR Python đang tắt theo cấu hình.", null);
        if (framesBase64.Count == 0 || rois.Count == 0)
            return (false, "Cần ít nhất 1 khung hình và 1 vùng ROI ô đỗ.", null);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(SlotBatchTimeout);

        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                frames_b64 = framesBase64,
                rois,
                min_stable_frames = Math.Max(3, Math.Clamp(minStableFrames, 3, 10)),
                min_confidence = Math.Max(0.55, Math.Clamp(minConfidence, 0.55, 1.0))
            });

            var client = _httpFactory.CreateClient(HttpClientName);
            using var content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post, _confirmSlotsUri) { Content = content };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);

            if (!response.IsSuccessStatusCode)
                return (false, $"Dịch vụ nhận diện ô trả về HTTP {(int)response.StatusCode}.", null);

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            var data = await JsonSerializer.DeserializeAsync<SlotConfirmResponseDto>(stream, cancellationToken: cts.Token);
            if (data == null)
                return (false, "Phản hồi xác nhận ô từ dịch vụ AI trống.", null);

            return (true, null, data);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, "Dịch vụ nhận diện ô quá thời gian phản hồi.", null);
        }
        catch (HttpRequestException)
        {
            return (false, "Không kết nối được dịch vụ AI Python trên loopback.", null);
        }
        catch (JsonException)
        {
            return (false, "Phản hồi JSON từ dịch vụ nhận diện ô không hợp lệ.", null);
        }
    }
}
