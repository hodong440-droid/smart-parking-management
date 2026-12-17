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
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<ReportingService>();
builder.Services.AddScoped<ParkingOperations>();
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
    using var seedTransaction = db.Database.BeginTransaction();
    DbInitializer.Initialize(db, balanced, exceptions);
    seedTransaction.Commit();
    return;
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

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
