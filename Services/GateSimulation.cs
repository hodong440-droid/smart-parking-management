using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

public record DemoEvent(string Plate, bool Entry, long SessionId, DateTime Time, string? Action = null);
public record DemoStatus(Guid Run, int LotId, string State, int Speed, int Total, string Message, DemoEvent[] Events,
    string Scenario = "basic", int Cars = 3);

// One playback per demo server. Serialize controls with the entire gate transaction.
public sealed class GateSimulation(IServiceScopeFactory scopes, SimulationGate gate, ILogger<GateSimulation> log)
    : BackgroundService
{
    private readonly SemaphoreSlim mutex = new(1, 1);
    private readonly SemaphoreSlim wake = new(0, 1);
    private readonly List<DemoEvent> events = [];
    private readonly Queue<(string Plate, long Id)> inside = new();
    private DemoStatus status = new(Guid.Empty, 0, "idle", 1, 0, "", []);
    private long last;
    private double remaining;
    private Reservation? winner;
    private bool verified;

    public DemoStatus Snapshot => Volatile.Read(ref status);

    public async Task<RestoreResult?> RestoreAsync(Guid run, int actor, SimulationRestore restore)
    {
        await mutex.WaitAsync();
        try
        {
            if (!gate.Enabled || run == Guid.Empty || status.State == "running") return null;
            var result = await restore.ApplyAsync(run, actor);
            if (result != null && status.Run == run)
            {
                events.Clear();
                inside.Clear();
                winner = null;
                verified = false;
                Volatile.Write(ref status, new DemoStatus(Guid.Empty, 0, "idle", 1, 0, "", []));
            }
            return result;
        }
        finally { mutex.Release(); }
    }

    private void Publish(string state, string message = "") =>
        Volatile.Write(ref status, status with { State = state, Message = message, Events = events.ToArray() });

    private void Advance()
    {
        var now = Stopwatch.GetTimestamp();
        if (status.State == "running")
            remaining -= Stopwatch.GetElapsedTime(last, now).TotalSeconds * status.Speed;
        last = now;
    }

    public async Task<DemoStatus?> ControlAsync(string command, Guid run, int lotId, int speed, string scenario, int cars)
    {
        await mutex.WaitAsync();
        try
        {
            if (!gate.Enabled || status.Run != run || speed is not (1 or 5 or 10)) return null;
            Advance();
            switch (command)
            {
                case "start" when status.State is "idle" or "done":
                    events.Clear();
                    inside.Clear();
                    remaining = 0;
                    winner = null;
                    verified = false;
                    var extra = scenario switch { "lock" => 2, "last" => 1, _ => 0 };
                    Volatile.Write(ref status, new DemoStatus(Guid.NewGuid(), lotId, "running", speed, cars*2+extra, "", [], scenario, cars));
                    break;
                case "confirm" when status.State == "review" && status.Scenario == "ocr":
                    verified = true;
                    remaining = 0;
                    Volatile.Write(ref status, status with { State = "running", Message = "" });
                    break;
                case "pause" when status.State == "running":
                    Publish("paused");
                    break;
                case "resume" when status.State == "paused":
                    remaining = Math.Max(0, remaining);
                    Volatile.Write(ref status, status with { State = "running", Speed = speed, Message = "" });
                    break;
                case "speed" when status.State is "running" or "paused":
                    Volatile.Write(ref status, status with { Speed = speed });
                    break;
                default: return null;
            }
            if (status.State == "running" && wake.CurrentCount == 0) wake.Release();
            return status;
        }
        finally { mutex.Release(); }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!gate.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (Snapshot.State != "running") await wake.WaitAsync(stoppingToken);
            await mutex.WaitAsync(stoppingToken);
            try
            {
                if (status.State != "running") continue;
                Advance();
                if (remaining <= 0)
                {
                    await StepAsync();
                    last = Stopwatch.GetTimestamp();
                    remaining = 5;
                }
            }
            catch (ParkingRule rule) { Publish("paused", rule.Message); }
            catch (Exception ex)
            {
                log.LogError(ex, "Lỗi phát sự kiện mô phỏng {Run}", status.Run);
                Publish("paused", "Đã dừng phát sự kiện. Kiểm tra lượt tại cổng trước khi tiếp tục.");
            }
            finally { mutex.Release(); }
            await Task.Delay(100, stoppingToken);
        }
    }

    private async Task StepAsync()
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await gate.VerifiedAsync(db) || !await db.ParkingLots.AnyAsync(l => l.Id == status.LotId && l.DemoLocation))
            throw new ParkingRule("Cần kiểm tra lại database và bãi mô phỏng.");
        var ops = scope.ServiceProvider.GetRequiredService<ParkingOperations>();
        db.SimulationRun = status.Run;
        var confirmation = new ParkingOperations.Confirmation(null, null, null, Guid.NewGuid(), null);
        var scenario = status.Scenario;
        if (scenario == "lock" && events.Count is 1 or 3)
        {
            var close = events.Count == 1;
            await ops.ChangeLotStatus(status.LotId, close ? "SUSPEND" : "REOPEN", simulationRun: status.Run);
            events.Add(new("", false, 0, DateTime.Now, close ? "Tạm khóa bãi" : "Mở lại bãi"));
        }
        else if (scenario == "last" && events.Count == status.Cars - 1)
        {
            winner = await RaceAsync(db);
            events.Add(new(winner.Plate, false, 0, DateTime.Now, "Giữ suất cuối · 1/2 khách"));
        }
        else if (inside.Count < status.Cars && events.Count < status.Cars + (scenario == "last" ? 1 : 0))
        {
            var plate = winner?.Plate ?? $"37D{97001 + events.Count}";
            var session = await ops.Enter(status.LotId, plate, winner?.Code, confirmation, simulationRun: status.Run);
            inside.Enqueue((plate, session.Id));
            events.Add(new(plate, true, session.Id, session.CheckInAt));
        }
        else
        {
            var car = inside.Peek();
            if (scenario == "ocr")
            {
                if (!verified)
                {
                    Publish("review", $"OCR mẫu đọc 37D97007. Biển lúc vào là {car.Plate}. Đối chiếu trước khi cho xe ra.");
                    return;
                }
                confirmation = confirmation with { OcrPlate = "37D97007", Verified = true, Reason = "Mô phỏng · Đã đối chiếu biển lúc vào" };
            }
            var departed = await db.ParkingSessions.Where(s => s.Id == car.Id && s.Status == SessionStatuses.Completed)
                .Select(s => s.CheckOutAt).SingleOrDefaultAsync();
            var time = departed ?? (await ops.Exit(status.LotId, car.Plate, confirmation, inspectedId: car.Id)).CheckOutAt!.Value;
            inside.Dequeue();
            events.Add(new(car.Plate, false, car.Id, time));
        }
        Publish(events.Count == status.Total ? "done" : "running");
    }

    private async Task<Reservation> RaceAsync(AppDbContext db)
    {
        var lot = await db.ParkingLots.AsNoTracking().WithCapacity().SingleAsync(l => l.Id == status.LotId);
        if (Availability.For(lot, DateTime.UtcNow).Free != 1 || lot.GateLatitude == null || lot.GateLongitude == null)
            throw new ParkingRule("Cần đúng một chỗ trống và vị trí cổng để tranh suất cuối.");
        var trip = new Journey(400, 120, true, lot.GateLatitude.Value, lot.GateLongitude.Value);
        async Task<Reservation?> TryHold(string plate)
        {
            using var scope = scopes.CreateScope();
            var services = scope.ServiceProvider;
            services.GetRequiredService<AppDbContext>().SimulationRun = status.Run;
            if (!await gate.VerifiedAsync(services.GetRequiredService<AppDbContext>()))
                throw new ParkingRule("Chưa xác minh database mô phỏng.");
            try
            {
                return await services.GetRequiredService<ParkingOperations>().Reserve(lot.Id, plate,
                    $"demo-{status.Run:N}-{plate}", trip, trip.Minutes, Guid.NewGuid(), LotTerms.Revision(lot), lastSpaceOnly: true);
            }
            catch (ParkingRule e) when (e.Code == "LOT_UNAVAILABLE") { return null; }
        }
        var attempts = await Task.WhenAll(TryHold("37D98001"), TryHold("37D98002"));
        if (attempts.Count(r => r != null) != 1)
            throw new ParkingRule("Sức chứa đã thay đổi. Kiểm tra lại các suất tại cổng.");
        return attempts.First(r => r != null)!;
    }
}
