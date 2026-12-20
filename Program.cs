using System.Threading.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options=>options.Filters.Add<RuleFilter>());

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
builder.Services.AddScoped<ParkingOperations>();
builder.Services.AddSingleton<SimulationGate>();
builder.Services.AddScoped<SimulationRestore>();
builder.Services.AddSingleton<GateSimulation>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<GateSimulation>());
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<GuestAccess>();
builder.Services.AddSingleton<IOtpSender, DemoOtpSender>();
builder.Services.AddHttpClient("driving", c =>
{
    c.Timeout = TimeSpan.FromSeconds(7);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("SmartParkingStudent/1.0");
}).RemoveAllLoggers();
builder.Services.AddScoped<RouteService>();
builder.Services.AddScoped<RenewalQuotes>();
builder.Services.AddSingleton<StaleSessionCleanupService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<StaleSessionCleanupService>());

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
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
});

var app = builder.Build();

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
app.UseStaticFiles();
app.UseRouting();
#if MEASURE_PARKING
ParkingProbe.Attach(app);
#endif
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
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
