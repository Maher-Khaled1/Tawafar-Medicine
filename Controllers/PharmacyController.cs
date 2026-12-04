using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.Services;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Controllers;

[Authorize(Roles = DbSeeder.Roles.PharmacyOwner)]
public class PharmacyController(
    IPharmacyDashboardService dashboardService,
    IInventoryService inventoryService,
    IReservationService reservationService,
    ITrustService trustService,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly IPharmacyDashboardService _dashboardService = dashboardService;
    private readonly IInventoryService _inventoryService = inventoryService;
    private readonly IReservationService _reservationService = reservationService;
    private readonly ITrustService _trustService = trustService;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpGet]
    public async Task<IActionResult> Index(int? pharmacyId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await _reservationService.ExpireOverdueReservationsAsync(cancellationToken);

        var result = await _dashboardService.GetOverviewAsync(userId, pharmacyId, cancellationToken);
        if (result.Status != PharmacyScopeStatus.Success)
        {
            return MapScopeError(result.Status);
        }

        return View(result.Data!);
    }

    [HttpGet]
    public async Task<IActionResult> Inventory(int? pharmacyId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var result = await _dashboardService.GetInventoryAsync(userId, pharmacyId, cancellationToken);
        if (result.Status == PharmacyScopeStatus.NoPharmacyOwned)
        {
            return RedirectToAction(nameof(Index));
        }

        if (result.Status != PharmacyScopeStatus.Success)
        {
            return MapScopeError(result.Status);
        }

        return View(result.Data!);
    }

    [HttpGet]
    public async Task<IActionResult> Reservations(int? pharmacyId, CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await _reservationService.ExpireOverdueReservationsAsync(cancellationToken);

        var result = await _dashboardService.GetReservationsAsync(userId, pharmacyId, cancellationToken);
        if (result.Status == PharmacyScopeStatus.NoPharmacyOwned)
        {
            return RedirectToAction(nameof(Index));
        }

        if (result.Status != PharmacyScopeStatus.Success)
        {
            return MapScopeError(result.Status);
        }

        return View(result.Data!);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmInventory(
        int pharmacyId,
        int? inventoryRecordId,
        string? returnAction,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var scopeStatus = await _dashboardService.VerifyPharmacyOwnershipAsync(
            user.Id,
            pharmacyId,
            inventoryRecordId,
            cancellationToken);

        if (scopeStatus != PharmacyScopeStatus.Success)
        {
            return MapScopeError(scopeStatus);
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _inventoryService.ConfirmInventoryAsync(
            pharmacyId,
            inventoryRecordId,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not confirm inventory.";
        }
        else
        {
            await _trustService.RecalculatePharmacyScoresAsync(pharmacyId);
            TempData["Success"] = inventoryRecordId.HasValue
                ? "Inventory item confirmed and verified."
                : $"Confirmed all {result.Data} inventory item(s) for this pharmacy.";
        }

        var targetAction = string.Equals(returnAction, nameof(Inventory), StringComparison.OrdinalIgnoreCase)
            ? nameof(Inventory)
            : nameof(Index);

        return RedirectToAction(targetAction, new { pharmacyId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpsertInventory(
        UpsertInventoryInputViewModel model,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var scopeStatus = await _dashboardService.VerifyPharmacyOwnershipAsync(
            user.Id,
            model.PharmacyId,
            inventoryRecordId: null,
            cancellationToken);

        if (scopeStatus != PharmacyScopeStatus.Success)
        {
            return MapScopeError(scopeStatus);
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Invalid inventory update request.";
            return RedirectToAction(nameof(Inventory), new { pharmacyId = model.PharmacyId });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _inventoryService.UpsertInventoryAsync(
            model.PharmacyId,
            model.MedicineId,
            model.Quantity,
            model.LowStockThreshold,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not save inventory item.";
        }
        else
        {
            await _trustService.RecalculatePharmacyScoresAsync(model.PharmacyId);
            TempData["Success"] =
                $"Inventory updated: Quantity = {result.Data!.Quantity}, Threshold = {result.Data.LowStockThreshold}, Status = {result.Data.Status}.";
        }

        return RedirectToAction(nameof(Inventory), new { pharmacyId = model.PharmacyId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmReservation(
        int reservationId,
        int pharmacyId,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var scopeStatus = await _dashboardService.VerifyReservationOwnershipAsync(
            user.Id,
            pharmacyId,
            reservationId,
            cancellationToken);

        if (scopeStatus != PharmacyScopeStatus.Success)
        {
            return MapScopeError(scopeStatus);
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _reservationService.ConfirmReservationAsync(
            reservationId,
            pharmacyId,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not confirm reservation.";
        }
        else
        {
            TempData["Success"] =
                $"Reservation #{reservationId} confirmed. Pickup code generated: {result.Data!.PickupCode} (valid for 2 hours).";
        }

        return RedirectToAction(nameof(Reservations), new { pharmacyId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FulfillReservation(
        FulfillReservationInputViewModel model,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var scopeStatus = await _dashboardService.VerifyReservationOwnershipAsync(
            user.Id,
            model.PharmacyId,
            model.ReservationId,
            cancellationToken);

        if (scopeStatus != PharmacyScopeStatus.Success)
        {
            return MapScopeError(scopeStatus);
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "Invalid 4-digit pickup code.";
            return RedirectToAction(nameof(Reservations), new { pharmacyId = model.PharmacyId });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _reservationService.FulfillReservationAsync(
            model.ReservationId,
            model.PharmacyId,
            model.PickupCode,
            user.Id,
            email);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not fulfill reservation.";
        }
        else
        {
            TempData["Success"] = $"Reservation #{model.ReservationId} verified and marked as Fulfilled.";
        }

        return RedirectToAction(nameof(Reservations), new { pharmacyId = model.PharmacyId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelReservation(
        CancelPharmacyReservationInputViewModel model,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var scopeStatus = await _dashboardService.VerifyReservationOwnershipAsync(
            user.Id,
            model.PharmacyId,
            model.ReservationId,
            cancellationToken);

        if (scopeStatus != PharmacyScopeStatus.Success)
        {
            return MapScopeError(scopeStatus);
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstModelError() ?? "A cancellation reason is required.";
            return RedirectToAction(nameof(Reservations), new { pharmacyId = model.PharmacyId });
        }

        var email = user.Email ?? user.UserName ?? string.Empty;
        var result = await _reservationService.CancelReservationAsync(
            model.ReservationId,
            user.Id,
            email,
            cancelledByPharmacy: true,
            model.CancelReason);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not cancel reservation.";
        }
        else
        {
            TempData["Success"] =
                $"Reservation #{model.ReservationId} was cancelled and the reserved units were restored to inventory.";
        }

        return RedirectToAction(nameof(Reservations), new { pharmacyId = model.PharmacyId });
    }

    private IActionResult MapScopeError(PharmacyScopeStatus status) => status switch
    {
        PharmacyScopeStatus.NotFound => NotFound(),
        _ => Forbid()
    };

    private string? GetFirstModelError() => ModelState.Values
        .SelectMany(v => v.Errors)
        .Select(e => e.ErrorMessage)
        .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
}
