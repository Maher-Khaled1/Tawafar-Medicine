using System.ComponentModel.DataAnnotations;
using Tawafar_v1.Models;

namespace Tawafar_v1.ViewModels;

public sealed class CreateReservationViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int PharmacyId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int MedicineId { get; set; }

    [Required]
    [Range(1, 3, ErrorMessage = "Reservation quantity must be between 1 and 3 units.")]
    public int Quantity { get; set; } = 1;

    public string? ReturnUrl { get; set; }
}

public sealed class MyReservationItemViewModel
{
    public int Id { get; init; }
    public int PharmacyId { get; init; }
    public int MedicineId { get; init; }

    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }

    public string PharmacyName { get; init; } = string.Empty;
    public string PharmacyDistrict { get; init; } = string.Empty;
    public string PharmacyGovernorate { get; init; } = string.Empty;
    public string PharmacyAddress { get; init; } = string.Empty;
    public string PharmacyPhone { get; init; } = string.Empty;

    public int Quantity { get; init; }
    public ReservationStatus Status { get; init; }
    public string? PickupCode { get; init; }
    public string? CancelReason { get; init; }

    public DateTime CreatedAtLocal { get; init; }
    public DateTime ExpiresAtLocal { get; init; }
    public bool IsWindowExpired { get; init; }

    public bool CanCancel =>
        Status == ReservationStatus.PendingConfirmation
        || Status == ReservationStatus.Confirmed;
}

public sealed class MyReservationsViewModel
{
    public IReadOnlyList<MyReservationItemViewModel> Reservations { get; init; } = [];
    public int ActiveCount { get; init; }
}
