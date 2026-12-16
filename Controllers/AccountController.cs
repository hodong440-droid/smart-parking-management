using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Helpers;
using SmartParking.Models;
using SmartParking.Models.ViewModels;

namespace SmartParking.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _context;

    public AccountController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToRoleDashboard();
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == model.Email.Trim().ToLower());

        var verification = user == null ? PasswordVerificationResult.Failed : PasswordHelper.Verify(user, model.Password);
        if (user == null || !user.IsActive || verification == PasswordVerificationResult.Failed)
        {
            HttpContext.RequestServices.GetRequiredService<ILogger<AccountController>>()
                .LogWarning("Đăng nhập bị từ chối. Mã yêu cầu {RequestId}", HttpContext.TraceIdentifier);
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không chính xác hoặc tài khoản đã bị khóa.");
            return View(model);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = PasswordHelper.HashPassword(model.Password);
            await _context.SaveChangesAsync();
        }

        await SignInUserAsync(user);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        TempData["Success"] = $"Xin chào, {user.FullName}!";
        return RedirectToRoleDashboard(user.Role);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "Đã đăng xuất.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return NotFound();

        return View(new ProfileViewModel
        {
            Email = user.Email,
            Role = user.Role,
            FullName = user.FullName,
            Phone = user.Phone
        });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return NotFound();

        model.Email = user.Email;
        model.Role = user.Role;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.Phone = model.Phone?.Trim() ?? string.Empty;

        if (!string.IsNullOrEmpty(model.NewPassword))
        {
            if (PasswordHelper.Verify(user, model.CurrentPassword) == PasswordVerificationResult.Failed)
                ModelState.AddModelError(nameof(model.CurrentPassword), "Vui lòng kiểm tra lại mật khẩu hiện tại.");
            if (!PasswordHelper.IsValidNew(model.NewPassword))
                ModelState.AddModelError(nameof(model.NewPassword), PasswordHelper.PolicyMessage);
            if (!ModelState.IsValid) return View(model);
            user.PasswordHash = PasswordHelper.HashPassword(model.NewPassword);
        }

        await _context.SaveChangesAsync();
        await SignInUserAsync(user);

        TempData["Success"] = "Cập nhật thông tin cá nhân thành công!";
        return RedirectToAction(nameof(Profile));
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task SignInUserAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("SessionVersion", user.SessionVersion.ToString("N"))
        };

        if (user.ParkingLotId.HasValue)
        {
            claims.Add(new Claim("ParkingLotId", user.ParkingLotId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    private IActionResult RedirectToRoleDashboard(string? role = null)
    {
        role ??= User.FindFirstValue(ClaimTypes.Role);
        return role switch
        {
            UserRoles.Admin => RedirectToAction("Index", "Admin"),
            UserRoles.Owner => RedirectToAction("Index", "Owner"),
            UserRoles.Staff => RedirectToAction("Index", "Staff"),
            _ => RedirectToAction("Index", "Home")
        };
    }
}
