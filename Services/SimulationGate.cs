using Microsoft.EntityFrameworkCore;
using SmartParking.Data;

namespace SmartParking.Services;

public sealed class SimulationGate(IHostEnvironment environment, IConfiguration config)
{
    public bool Enabled { get; private set; }

    public bool Eligible(AppDbContext db) =>
        environment.IsDevelopment() &&
        config.GetValue<bool>("Simulation:Enabled") &&
        IsTestDatabase(db);

    internal static bool IsTestDatabase(AppDbContext db)
    {
        var name = db.Database.GetDbConnection().Database;
        return name == Environment.GetEnvironmentVariable("SP_TEST_DB") &&
            System.Text.RegularExpressions.Regex.IsMatch(name, @"^SmartParking_Test_P23_[A-F0-9]{8}\z");
    }

    public async Task<bool> VerifiedAsync(AppDbContext db)
    {
        if (!Eligible(db)) return false;
        var name = db.Database.GetDbConnection().Database;
        return await db.Database.SqlQuery<int>($"""
            SELECT 1 AS [Value] FROM sys.extended_properties
            WHERE class = 0 AND name = N'SmartParking.Simulation'
              AND CONVERT(nvarchar(128), value) = DB_NAME() AND DB_NAME() = {name}
            """).AnyAsync();
    }

    public async Task InitializeAsync(AppDbContext db) => Enabled = await VerifiedAsync(db);

    public static void MarkNewSample(AppDbContext db) => db.Database.ExecuteSqlRaw("""
        DECLARE @sample sysname = DB_NAME();
        EXEC sys.sp_addextendedproperty @name=N'SmartParking.Simulation', @value=@sample;
        """);
}
