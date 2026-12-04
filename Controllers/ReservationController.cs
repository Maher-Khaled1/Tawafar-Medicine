using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.Services;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Controllers;

[Authorize]
public class ReservationController(
    ApplicationDbContext context,
    IReservationService reservationService,
    UserManager<ApplicationUser> userManager) : Controller
{
    private readonly ApplicationDbContext _context = context;
    private readonly IReservationService _reservationService = reservationService;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    [HttpGet]
    public async Task<IActionResult> MyReservations(CancellationToken cancellationToken)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await _reservationService.ExpireOverdueReservationsAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;

        var rows = await _context.Reservations
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                r.PharmacyId,
                r.MedicineId,
                MedicineNameEn = r.Medicine.NameEn,
                MedicineNameAr = r.Medicine.NameAr,
                r.Medicine.GenericName,
                r.Medicine.Strength,
                r.Medicine.DosageForm,
                r.Medicine.PrescriptionType,
                PharmacyName = r.Pharmacy.Name,
                PharmacyDistrict = r.Pharmacy.District,
                PharmacyGovernorate = r.Pharmacy.Governorate,
                PharmacyAddress = r.Pharmacy.Address,
                PharmacyPhone = r.Pharmacy.Phone,
                r.Quantity,
                r.Status,
                r.PickupCode,
                r.CancelReason,
                r.CreatedAt,
                r.ExpiresAt
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new MyReservationItemViewModel
        {
            Id = r.Id,
            PharmacyId = r.PharmacyId,
            MedicineId = r.MedicineId,
            MedicineNameEn = r.MedicineNameEn,
            MedicineNameAr = r.MedicineNameAr,
            GenericName = r.GenericName,
            Strength = r.Strength,
            DosageForm = r.DosageForm,
            PrescriptionType = r.PrescriptionType,
            PharmacyName = r.PharmacyName,
            PharmacyDistrict = r.PharmacyDistrict,
            PharmacyGovernorate = r.PharmacyGovernorate,
            PharmacyAddress = r.PharmacyAddress,
            PharmacyPhone = r.PharmacyPhone,
            Quantity = r.Quantity,
            Status = r.Status,
            PickupCode = r.Status == ReservationStatus.Confirmed ? r.PickupCode : null,
            CancelReason = r.CancelReason,
            CreatedAtLocal = EgyptTimeHelper.UtcToEgyptLocal(r.CreatedAt),
            ExpiresAtLocal = EgyptTimeHelper.UtcToEgyptLocal(r.ExpiresAt),
            IsWindowExpired = (r.Status == ReservationStatus.PendingConfirmation
                               || r.Status == ReservationStatus.Confirmed)
                              && r.ExpiresAt <= utcNow
        }).ToList();

        var viewModel = new MyReservationsViewModel
        {
            Reservations = items,
            ActiveCount = items.Count(r =>
                r.Status == ReservationStatus.PendingConfirmation
                || r.Status == ReservationStatus.Confirmed)
        };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateReservationViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));

            TempData["Error"] = firstError ?? "Invalid reservation request.";
            return RedirectToLocalOrHome(model.ReturnUrl);
        }

        var result = await _reservationService.CreateReservationAsync(
            userId,
            model.PharmacyId,
            model.MedicineId,
            model.Quantity);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not create reservation.";
            return RedirectToLocalOrHome(model.ReturnUrl);
        }

        TempData["Success"] =
            $"Reservation #{result.Data!.Id} submitted for {result.Data.Quantity} unit(s). Awaiting pharmacy confirmation.";
        return RedirectToAction(nameof(MyReservations));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason = null)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var ownsReservation = await _context.Reservations
            .AsNoTracking()
            .AnyAsync(r => r.Id == id && r.UserId == user.Id);

        if (!ownsReservation)
        {
            TempData["Error"] = "Reservation not found.";
            return RedirectToAction(nameof(MyReservations));
        }

        var result = await _reservationService.CancelReservationAsync(
            id,
            user.Id,
            user.Email ?? user.UserName ?? string.Empty,
            cancelledByPharmacy: false,
            reason);

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Could not cancel reservation.";
        }
        else
        {
            TempData["Success"] = $"Reservation #{id} was cancelled and the reserved units were released.";
        }

        return RedirectToAction(nameof(MyReservations));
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
