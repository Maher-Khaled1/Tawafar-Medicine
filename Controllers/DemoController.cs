using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tawafar_v1.Data;
using Tawafar_v1.Models;

namespace Tawafar_v1.Controllers;

[AllowAnonymous]
public class DemoController(
    IWebHostEnvironment environment,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) : Controller
{
    private static readonly IReadOnlyDictionary<string, (string Email, string Label)> DemoRoleMap =
        new Dictionary<string, (string Email, string Label)>(StringComparer.OrdinalIgnoreCase)
        {
            [DbSeeder.Roles.User] = ("user@tawafar.eg", "Demo User"),
            [DbSeeder.Roles.PharmacyOwner] = ("pharmacy@tawafar.eg", "Demo Pharmacy Owner"),
            [DbSeeder.Roles.Admin] = ("admin@tawafar.eg", "Demo Admin")
        };

    private readonly IWebHostEnvironment _environment = environment;
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickLogin(string role, string? returnUrl = null)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(role) || !DemoRoleMap.TryGetValue(role.Trim(), out var target))
        {
            TempData["Error"] = "Unknown demo role selected.";
            return RedirectToAction("Index", "Home");
        }

        var user = await _userManager.FindByEmailAsync(target.Email);
        if (user is null)
        {
            TempData["Error"] = $"Demo account '{target.Email}' was not found.";
            return RedirectToAction("Index", "Home");
        }

        await _signInManager.SignOutAsync();
        await _signInManager.SignInAsync(user, isPersistent: false);

        TempData["Success"] = $"Signed in as {target.Label} ({target.Email}).";

        if (!string.IsNullOrWhiteSpace(returnUrl)
            && Url.IsLocalUrl(returnUrl)
            && IsSafeReturnUrlForRole(returnUrl, role.Trim()))
        {
            return LocalRedirect(returnUrl);
        }

        return role.Trim() switch
        {
            DbSeeder.Roles.PharmacyOwner => RedirectToAction("Index", "Pharmacy"),
            DbSeeder.Roles.Admin => RedirectToAction("Index", "Admin"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    private static bool IsSafeReturnUrlForRole(string returnUrl, string role)
    {
        if (returnUrl.StartsWith("/Identity", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (returnUrl.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(role, DbSeeder.Roles.Admin, StringComparison.OrdinalIgnoreCase);
        }

        if (returnUrl.StartsWith("/Pharmacy", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(role, DbSeeder.Roles.PharmacyOwner, StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }
}
