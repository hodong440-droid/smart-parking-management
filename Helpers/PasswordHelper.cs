using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using System.Text;
using SmartParking.Models;

namespace SmartParking.Helpers;

public static class PasswordHelper
{
    private static readonly PasswordHasher<User> Hasher = new();
    public const string PolicyMessage = "Mật khẩu mới phải có từ 8 đến 128 ký tự và không được để trống.";

    public static bool IsValidNew(string? password) =>
        !string.IsNullOrWhiteSpace(password) && password.Length is >= 8 and <= 128;

    public static string HashPassword(string password) => Hasher.HashPassword(null!, password);

    public static PasswordVerificationResult Verify(User user, string? password)
    {
        if (string.IsNullOrEmpty(password)) return PasswordVerificationResult.Failed;
        var stored = user.PasswordHash;
        try
        {
            if (stored.Length == 64 && stored.All(Uri.IsHexDigit))
            {
                // Read-only compatibility for accounts created before phase 1.
                var digest = SHA256.HashData(Encoding.UTF8.GetBytes($"SmartParking_Salt_{password}"));
                return CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(stored))
                    ? PasswordVerificationResult.SuccessRehashNeeded : PasswordVerificationResult.Failed;
            }
            return Hasher.VerifyHashedPassword(user, stored, password);
        }
        catch (FormatException) { return PasswordVerificationResult.Failed; }
    }
}
