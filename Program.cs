using System.Threading.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Services;

var builder = WebApplication.CreateBuilder(args);
if (args.Contains("--check-production"))
{
    var issues = DeploymentChecks.Missing(builder.Configuration, builder.Environment).ToArray();
    foreach (var issue in issues) Console.Error.WriteLine($"Kiểm tra: {issue}");
    Console.WriteLine("Chỉ kiểm tra cấu hình. Cọc trực tuyến và thanh toán mô phỏng không hoạt động trong Production.");
    Environment.ExitCode = issues.Length == 0 ? 0 : 2;
    return;
}
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(options =>
    {
        options.UseUtcTimestamp = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    });
}

builder.Services.AddScoped<LoginSecurity>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<RuleFilter>();
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
#if MEASURE_PARKING
        .AddInterceptors(new ParkingProbe())
#endif
    );

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.Events.OnValidatePrincipal = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var role = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
            if (!int.TryParse(ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
                !Guid.TryParse(ctx.Principal?.FindFirstValue("SessionVersion"), out var version) ||
                !await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Role == role && u.IsActive &&
                    u.SessionVersion == version, ctx.HttpContext.RequestAborted))
            {
                ctx.RejectPrincipal();
                ctx.Options.CookieManager.DeleteCookie(ctx.HttpContext, ctx.Options.Cookie.Name!,
                    ctx.Options.Cookie.Build(ctx.HttpContext));
            }
        };
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddSignalR();
builder.Services.AddScoped<ParkingUpdates>();
builder.Services.AddScoped<ParkingAlerts>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<ReportingService>();
builder.Services.AddScoped<OccupancyReport>();
builder.Services.AddHostedService<CapacityHistory>();
builder.Services.AddHostedService<ReservationExpiryService>();
builder.Services.AddScoped<ParkingOperations>();
builder.Services.AddScoped<SlotMonitoringService>();
builder.Services.AddSingleton<SimulationGate>();
builder.Services.AddScoped<SimulationRestore>();
builder.Services.AddSingleton<GateSimulation>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<GateSimulation>());
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<GuestAccess>();
builder.Services.AddHttpClient(SmsOtpSender.ClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
    .RemoveAllLoggers()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Otp:DemoEnabled"))
    builder.Services.AddSingleton<IOtpSender, DemoOtpSender>();
else
    builder.Services.AddSingleton<IOtpSender, SmsOtpSender>();
builder.Services.AddHttpClient("driving", c =>
{
    c.Timeout = TimeSpan.FromSeconds(7);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("SmartParkingStudent/1.0");
}).RemoveAllLoggers();
builder.Services.AddHttpClient(AnprClient.HttpClientName, c =>
{
    // Each ANPR call has its own linked deadline; allow the longer slot batch ceiling.
    c.Timeout = AnprClient.SlotBatchTimeout + TimeSpan.FromSeconds(5);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("SmartParkingAnprProxy/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseProxy = false,
    UseCookies = false
})
.RemoveAllLoggers();
builder.Services.AddSingleton<AnprClient>();
builder.Services.AddScoped<RouteService>();
builder.Services.AddSingleton<IFeedbackTransport, GmailTransport>();
builder.Services.AddSingleton<FeedbackMail>();
builder.Services.AddScoped<RenewalQuotes>();
builder.Services.AddSingleton<StaleSessionCleanupService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<StaleSessionCleanupService>());

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("StaffLogin", context => RateLimitPartition.GetFixedWindowLimiter(
        "login/" + context.Connection.RemoteIpAddress, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = async (rejection, token) =>
    {
        var response = rejection.HttpContext.Response;
        if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
            response.Headers.RetryAfter = Math.Ceiling(delay.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (rejection.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == "StaffLogin")
        {
            response.ContentType = "text/plain; charset=utf-8";
            await response.WriteAsync("Có quá nhiều yêu cầu đăng nhập. Vui lòng quay lại và thử sau một phút.", token);
        }
    };
    options.AddPolicy("Feedback", context => RateLimitPartition.GetFixedWindowLimiter(
        "feedback/" + context.Connection.RemoteIpAddress, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0
        }));
    options.AddPolicy("RouteEstimate", context => RateLimitPartition.GetFixedWindowLimiter(
        "routes/" + context.Connection.RemoteIpAddress, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 90,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.AddPolicy("PublicLookup", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("AnprRead", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: "anpr/" + (httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

if (args.Contains("--gate-only-preview") || args.Contains("--gate-only-apply"))
{
    var apply = args.Contains("--gate-only-apply");
    if (apply && args.Contains("--gate-only-preview")) throw new InvalidOperationException("Chỉ chọn một chế độ D17.");
    var expected = args.FirstOrDefault(a=>a.StartsWith("--expected-db=",StringComparison.OrdinalIgnoreCase))?.Split('=',2)[1].Trim();
    using var scope=app.Services.CreateScope();
    await GateOnlyUpgrade.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),app.Environment.IsDevelopment(),expected,apply,args.Contains("--confirm-local-gate-only"));
    return;
}

if (args.Contains("--seed-portfolio-preview") || args.Contains("--seed-portfolio-apply"))
{
    var hasPreview = args.Contains("--seed-portfolio-preview");
    var hasApply = args.Contains("--seed-portfolio-apply");
    if (hasPreview && hasApply)
        throw new InvalidOperationException("Không được truyền đồng thời --seed-portfolio-preview và --seed-portfolio-apply.");

    var expectedDbArg = args.FirstOrDefault(a => a.StartsWith("--expected-db=", StringComparison.OrdinalIgnoreCase));
    var expectedDb = expectedDbArg?.Split('=', 2)[1].Trim();

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var guestAccess = scope.ServiceProvider.GetRequiredService<GuestAccess>();
    var summary = await PortfolioSampleSeed.RunAsync(db, guestAccess, app.Environment.IsDevelopment(), hasApply, expectedDb);
    Console.WriteLine($"[PortfolioSeed] Mode={(summary.Applied ? "APPLY" : "PREVIEW-DRYRUN")} DB={summary.DatabaseName} Lots=+{summary.LotsAdded} Slots=+{summary.SlotsAdded} Cameras=+{summary.CamerasAdded} ROIs=+{summary.RoisAdded} Open=+{summary.OpenSessionsAdded} Completed=+{summary.CompletedSessionsAdded} Payments=+{summary.PaymentsAdded} Holds=+{summary.ReservationsAdded}");
    foreach (var line in summary.Notes)
        Console.WriteLine("  " + line);
    return;
}

if (app.Environment.IsDevelopment() && args.Contains("--seed-demo"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var balanced = args.Contains("--balanced");
    var exceptions = args.Contains("--exceptions");
    if (balanced && exceptions) throw new InvalidOperationException("Chỉ chọn một bộ dữ liệu thử.");
    if ((balanced || exceptions) && !db.Database.GetDbConnection().Database.StartsWith("SmartParking_Test_", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Chỉ tạo bộ thử trong database SmartParking_Test_ mới.");
    var simulation = scope.ServiceProvider.GetRequiredService<SimulationGate>();
    var markSample = simulation.Eligible(db);
    if (app.Configuration.GetValue<bool>("Simulation:Enabled") && !markSample)
        throw new InvalidOperationException("Chỉ nạp dữ liệu mô phỏng vào database demo riêng.");
    using var seedTransaction = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable);
    if (markSample && (db.Users.Any() || db.ParkingLots.Any()))
        throw new InvalidOperationException("Chỉ đánh dấu mô phỏng khi nạp lần đầu vào database trống.");
    DbInitializer.Initialize(db, balanced, exceptions);
    if (markSample) SimulationGate.MarkNewSample(db);
    seedTransaction.Commit();
    return;
}

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<SimulationGate>()
        .InitializeAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.ContentSecurityPolicy = "frame-ancestors 'self'; base-uri 'self'; object-src 'none'; form-action 'self'";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
#if MEASURE_PARKING
ParkingProbe.Attach(app);
#endif
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.GetEndpoint()?.Metadata.GetMetadata<RawImageStreamOnlyAttribute>() != null)
    {
        var rawCt = context.Request.ContentType ?? "";
        var mediaType = rawCt.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (mediaType is not ("image/png" or "image/jpeg" or "image/webp"))
        {
            context.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { fallback = false, message = "Chỉ chấp nhận luồng byte ảnh PNG, JPEG hoặc WebP; không dùng multipart." });
            return;
        }
        if (!context.Request.Headers.TryGetValue("RequestVerificationToken", out var csrfHeader) ||
            string.IsNullOrWhiteSpace(csrfHeader.ToString()))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { fallback = false, message = "Thiếu header RequestVerificationToken." });
            return;
        }
        if (context.Request.ContentLength is long cl && cl > 4_194_304)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { fallback = false, message = "Ảnh vượt giới hạn 4 MB." });
            return;
        }
    }
    if (context.GetEndpoint()?.Metadata.GetMetadata<SlotBatchUploadLimitAttribute>() is SlotBatchUploadLimitAttribute batchLimit)
    {
        if (context.Request.ContentLength is long batchCl && batchCl > batchLimit.MaxBytes)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync($"Tổng dung lượng khung hình vượt giới hạn {batchLimit.MaxBytes / (1024 * 1024)} MB.");
            return;
        }
    }
    if (context.User.Identity?.IsAuthenticated == true || context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/Booking"))
        context.Response.Headers.CacheControl = "private, no-store";
    await next();
});

app.MapStaticAssets();
app.MapHub<CapacityHub>("/live/capacity");
app.MapHub<DashboardHub>("/live/dashboard", options => options.CloseOnAuthenticationExpiration = true);

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
