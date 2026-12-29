using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed class LoginSecurity(AppDbContext db)
{
    public const int Limit = 5, Minutes = 15;
    public const string Failed = "Login.Failed", Locked = "Login.Locked",
        Unlocked = "Login.Unlocked", Success = "Login.Success", Denied = "Login.Denied";

    public static readonly IReadOnlyDictionary<string, string> Labels = new Dictionary<string, string>
    {
        [Failed] = "Đăng nhập sai", [Locked] = "Khóa tạm thời", [Unlocked] = "Quản trị viên mở khóa",
        [Success] = "Đăng nhập lại thành công", [Denied] = "Từ chối đăng nhập"
    };

    // Giữ khóa theo tài khoản cho tới khi ghi xong sự kiện trong cùng giao dịch.
    private Task<User?> ReadUserAsync(int id, CancellationToken ct) => db.Users
        .FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}")
        .SingleOrDefaultAsync(ct);

    private IQueryable<AuditEvent> State(int id) => db.AuditEvents.AsNoTracking()
        .Where(e => e.TargetType == "Login" && e.TargetId == id && e.Action != Denied)
        .OrderByDescending(e => e.Id);

    public static bool Active(AuditEvent? last, DateTime now) =>
        last?.Action == Locked && last.OccurredUtc.AddMinutes(Minutes) > now;

    public static string NextFailure(IEnumerable<AuditEvent> recent) =>
        recent.TakeWhile(e => e.Action == Failed).Count() >= Limit - 1 ? Locked : Failed;

    public async Task<User?> AuthenticateAsync(string email, string password, CancellationToken ct)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var id = await db.Users.AsNoTracking().Where(u => u.Email.ToLower() == normalized)
            .Select(u => (int?)u.Id).FirstOrDefaultAsync(ct);
        if (id == null)
        {
            await db.RecordLoginAsync(0, Failed, null, ct);
            return null;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await ReadUserAsync(id.Value, ct);
        var recent = await State(id.Value).Take(Limit).ToListAsync(ct);
        var last = recent.FirstOrDefault();
        string? action = null;
        if (user == null || !user.IsActive || !string.Equals(user.Email, normalized, StringComparison.OrdinalIgnoreCase)
            || Active(last, DateTime.UtcNow))
            action = Denied;
        else
        {
            var verification = PasswordHelper.Verify(user, password);
            if (verification == PasswordVerificationResult.Failed)
                action = NextFailure(recent);
            else
            {
                if (verification == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    user.PasswordHash = PasswordHelper.HashPassword(password);
                    await db.SaveChangesAsync(ct);
                }
                if (last?.Action is Failed or Locked) action = Success;
            }
        }
        if (action != null) await db.RecordLoginAsync(id.Value, action, null, ct);
        await tx.CommitAsync(ct);
        return action is null or Success ? user : null;
    }

    public async Task<bool> UnlockAsync(int id, long eventId, int actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await ReadUserAsync(id, ct);
        var last = await State(id).FirstOrDefaultAsync(ct);
        if (user?.IsActive != true || last?.Id != eventId || !Active(last, DateTime.UtcNow)) return false;
        await db.RecordLoginAsync(id, Unlocked, actor, ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
