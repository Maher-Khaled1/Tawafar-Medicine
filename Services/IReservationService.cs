using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Manages medicine reservation lifecycle, atomic stock deduction/restoration, and pickup verification.
/// </summary>
public interface IReservationService
{
    Task<ServiceResult<Reservation>> CreateReservationAsync(
        string userId,
        int pharmacyId,
        int medicineId,
        int quantity);

    Task<ServiceResult<Reservation>> ConfirmReservationAsync(
        int reservationId,
        int pharmacyId,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<Reservation>> FulfillReservationAsync(
        int reservationId,
        int pharmacyId,
        string pickupCode,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<Reservation>> CancelReservationAsync(
        int reservationId,
        string actorUserId,
        string actorEmail,
        bool cancelledByPharmacy,
        string? reason);

    Task<int> ExpireOverdueReservationsAsync(CancellationToken cancellationToken = default);
}
