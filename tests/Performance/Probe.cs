using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SmartParking.Data;

// Compiled only for the disposable, sequential benchmark.
internal sealed class ParkingProbe : DbCommandInterceptor
{
    private sealed class Sample { public int Commands; public long? LockUs; }
    private static readonly AsyncLocal<Sample?> Current = new();

    private sealed class Observer<T>(Action<T> onNext) : IObserver<T>
    {
        public void OnNext(T value) => onNext(value);
        public void OnError(Exception error) { }
        public void OnCompleted() { }
    }

    public static void Attach(WebApplication app)
    {
        var database = new SqlConnectionStringBuilder(app.Configuration.GetConnectionString("DefaultConnection")).InitialCatalog;
        if (!app.Environment.IsDevelopment() || !database.StartsWith("SmartParking_Test_P23_"))
            throw new InvalidOperationException("Disposable benchmark database required.");
        var file = Path.Combine(Path.GetTempPath(), database + ".jsonl");
        DiagnosticListener.AllListeners.Subscribe(new Observer<DiagnosticListener>(listener =>
        {
            if (listener.Name == "Microsoft.EntityFrameworkCore")
                listener.Subscribe(new Observer<KeyValuePair<string, object?>>(ev =>
                {
                    if (ev.Value is CommandExecutedEventData && Current.Value is { } s) s.Commands++;
                }), name => name == RelationalEventId.CommandExecuted.Name);
        }));
        app.Use(async (ctx, next) =>
        {
            var db = ctx.RequestServices.GetRequiredService<AppDbContext>();
            await db.Database.OpenConnectionAsync();
            var conn = (SqlConnection)db.Database.GetDbConnection();
            conn.StatisticsEnabled = true;
            conn.ResetStatistics();
            var sample = Current.Value = new Sample();
            var bytes = GC.GetTotalAllocatedBytes(true);
            var start = Stopwatch.GetTimestamp();
            try
            {
                await next();
                var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                var allocated = GC.GetTotalAllocatedBytes(true) - bytes;
                var stats = conn.RetrieveStatistics();
                var line = JsonSerializer.Serialize(new {
                    path = ctx.Request.Path.Value, ms, allocated,
                    sample.Commands, trips = stats["ServerRoundtrips"], rows = stats["SelectRows"], sample.LockUs
                });
                await File.AppendAllTextAsync(file, line + Environment.NewLine);
            }
            finally
            {
                Current.Value = null;
                conn.StatisticsEnabled = false;
                await db.Database.CloseConnectionAsync();
            }
        });
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData data, InterceptionResult<int> result, CancellationToken token = default)
    {
        if (Current.Value != null && command.CommandText.Contains("sys.sp_getapplock"))
        {
            var p = command.CreateParameter();
            p.ParameterName = "@ProbeUs";
            p.Direction = ParameterDirection.Output;
            p.DbType = DbType.Int64;
            command.Parameters.Add(p);
            command.CommandText = "DECLARE @ProbeStart datetime2=SYSUTCDATETIME(); " + command.CommandText +
                " SET @ProbeUs=DATEDIFF_BIG(microsecond,@ProbeStart,SYSUTCDATETIME());";
        }
        return new(result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData data,
        int result, CancellationToken token = default)
    {
        if (Current.Value is { } sample && command.Parameters.Contains("@ProbeUs"))
            sample.LockUs = (long)command.Parameters["@ProbeUs"].Value!;
        return new(result);
    }
}
