using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tawafar_v1.Models;
using Tawafar_v1.Services;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Controllers;

[Authorize]
public class ConfirmationController(
    ITrustService trustService,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly ITrustService _trustService = trustService;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(SubmitConfirmationViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid || !Enum.IsDefined(model.Result))
        {
            TempData["Error"] = "Please select a valid availability confirmation option.";
            return RedirectToLocalOrHome(model.ReturnUrl);
        }

        var result = await _trustService.SubmitConfirmationAsync(
            userId,
            model.PharmacyId,
            model.MedicineId,
            model.Result);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not submit availability confirmation.";
            return RedirectToLocalOrHome(model.ReturnUrl);
        }

        TempData["Success"] = model.Result switch
        {
            ConfirmationResult.Available =>
                "Thank you! You confirmed this medicine is available at the pharmacy.",
            ConfirmationResult.OutOfStock =>
                "Thank you! Your out-of-stock report was recorded to help keep availability accurate.",
            ConfirmationResult.Discrepancy =>
                "Thank you! Your stock discrepancy report was recorded for review.",
            _ => "Thank you! Your availability confirmation was recorded."
        };

        return RedirectToLocalOrHome(model.ReturnUrl);
    }

    private IActionResult RedirectToLocalOrHome(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
