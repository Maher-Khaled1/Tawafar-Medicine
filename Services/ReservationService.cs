using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements Tawafar reservation rules: validation, atomic stock updates, pickup code generation, and auditing.
/// </summary>
public sealed class ReservationService(
    ApplicationDbContext context,
    IAuditService auditService,
    IInventoryService inventoryService,
    ITrustService trustService) : IReservationService
{
    private const int MinReservationQuantity = 1;
    private const int MaxReservationQuantity = 3;
    private const int MaxActiveReservationsPerUser = 2;

    private readonly ApplicationDbContext _context = context;
    private readonly IAuditService _auditService = auditService;
    private readonly IInventoryService _inventoryService = inventoryService;
    private readonly ITrustService _trustService = trustService;

    public async Task<ServiceResult<Reservation>> CreateReservationAsync(
        string userId,
        int pharmacyId,
        int medicineId,
        int quantity)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ServiceResult<Reservation>.Failure("User ID is required.");
        }

        if (quantity < MinReservationQuantity || quantity > MaxReservationQuantity)
        {
            return ServiceResult<Reservation>.Failure(
                $"Reservation quantity must be between {MinReservationQuantity} and {MaxReservationQuantity} units.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return ServiceResult<Reservation>.Failure("User not found.");
        }

        var pharmacy = await _context.Pharmacies.FirstOrDefaultAsync(p => p.Id == pharmacyId);
        if (pharmacy is null || pharmacy.VerificationStatus != VerificationStatus.Verified)
        {
            return ServiceResult<Reservation>.Failure("Only verified pharmacies accept reservations.");
        }

        var currentEgyptTime = EgyptTimeHelper.GetEgyptLocalTimeOfDay();
        if (!EgyptTimeHelper.IsOpenNow(pharmacy.OpeningTime, pharmacy.ClosingTime, currentEgyptTime))
        {
            var hours = EgyptTimeHelper.FormatHoursRange(pharmacy.OpeningTime, pharmacy.ClosingTime);
            return ServiceResult<Reservation>.Failure(
                $"{pharmacy.Name} is currently closed ({hours} Egypt time). Reservations are only accepted while open.");
        }

        var medicine = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == medicineId);
        if (medicine is null || !medicine.IsActive)
        {
            return ServiceResult<Reservation>.Failure("Medicine not found or inactive.");
        }

        if (medicine.PrescriptionType == PrescriptionType.Controlled)
        {
            return ServiceResult<Reservation>.Failure("Controlled medicines cannot be reserved.");
        }

        await ExpireOverdueReservationsAsync();

        var activeReservationsCount = await _context.Reservations
            .CountAsync(r => r.UserId == userId
                          && (r.Status == ReservationStatus.PendingConfirmation
                              || r.Status == ReservationStatus.Confirmed));

        if (activeReservationsCount >= MaxActiveReservationsPerUser)
        {
            return ServiceResult<Reservation>.Failure(
                $"You can have at most {MaxActiveReservationsPerUser} active reservations at a time.");
        }

        var now = DateTime.UtcNow;

        return await _context.ExecuteRetryableAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var inventoryRecord = await _context.InventoryRecords
                .FirstOrDefaultAsync(i => i.PharmacyId == pharmacyId && i.MedicineId == medicineId);

            if (inventoryRecord is null)
            {
                return ServiceResult<Reservation>.Failure("This medicine is not listed at the selected pharmacy.");
            }

            var latestTimestamp = inventoryRecord.LastVerified.HasValue && inventoryRecord.LastVerified.Value > inventoryRecord.LastUpdated
                ? inventoryRecord.LastVerified.Value
                : inventoryRecord.LastUpdated;

            if (inventoryRecord.IsUnderReview || (now - latestTimestamp) > TimeSpan.FromHours(48))
            {
                return ServiceResult<Reservation>.Failure("Cannot reserve an item whose availability is currently Unknown.");
            }

            var currentDerivedStatus = _inventoryService.DeriveStatus(
                inventoryRecord.Quantity,
                inventoryRecord.LowStockThreshold);

            if (currentDerivedStatus != AvailabilityStatus.Available && currentDerivedStatus != AvailabilityStatus.LowStock)
            {
                return ServiceResult<Reservation>.Failure("This medicine is currently out of stock.");
            }

            if (quantity > inventoryRecord.Quantity)
            {
                return ServiceResult<Reservation>.Failure("Requested quantity exceeds available stock.");
            }

            // Atomic stock deduction guarded by Quantity >= quantity and !IsUnderReview.
            var rowsAffected = await _context.InventoryRecords
                .Where(i => i.Id == inventoryRecord.Id
                         && !i.IsUnderReview
                         && i.Quantity >= quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(i => i.Quantity, i => i.Quantity - quantity));

            if (rowsAffected == 0)
            {
                await transaction.RollbackAsync();
                return ServiceResult<Reservation>.Failure("Insufficient stock available for reservation.");
            }

            await _context.Entry(inventoryRecord).ReloadAsync();
            inventoryRecord.Status = _inventoryService.DeriveStatus(
                inventoryRecord.Quantity,
                inventoryRecord.LowStockThreshold);

            var reservation = new Reservation
            {
                UserId = userId,
                PharmacyId = pharmacyId,
                MedicineId = medicineId,
                Quantity = quantity,
                Status = ReservationStatus.PendingConfirmation,
                CreatedAt = now,
                ExpiresAt = now.AddMinutes(10)
            };

            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            await _auditService.LogAsync(
                user.Id,
                user.Email,
                "ReservationCreated",
                "Reservation",
                reservation.Id.ToString(),
                $"Created reservation for {quantity} unit(s) of Medicine #{medicineId} at Pharmacy #{pharmacyId}. Remaining stock={inventoryRecord.Quantity}, Status={inventoryRecord.Status}.");

            await transaction.CommitAsync();
            return ServiceResult<Reservation>.Success(reservation);
        });
    }

    public async Task<ServiceResult<Reservation>> ConfirmReservationAsync(
        int reservationId,
        int pharmacyId,
        string actorUserId,
        string actorEmail)
    {
        var reservation = await _context.Reservations
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.PharmacyId == pharmacyId);

        if (reservation is null)
        {
            return ServiceResult<Reservation>.Failure("Reservation not found for this pharmacy.");
        }

        if (reservation.Status != ReservationStatus.PendingConfirmation)
        {
            return ServiceResult<Reservation>.Failure(
                $"Only pending reservations can be confirmed (current status: {reservation.Status}).");
        }

        var now = DateTime.UtcNow;
        if (reservation.ExpiresAt <= now)
        {
            return ServiceResult<Reservation>.Failure("Reservation confirmation window has expired.");
        }

        reservation.Status = ReservationStatus.Confirmed;
        reservation.PickupCode = RandomNumberGenerator.GetInt32(1000, 10000).ToString();
        reservation.ExpiresAt = now.AddHours(2);

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            actorUserId,
            actorEmail,
            "ReservationConfirmed",
            "Reservation",
            reservation.Id.ToString(),
            $"Confirmed reservation #{reservation.Id} for Pharmacy #{pharmacyId} with pickup code generated. ExpiresAt={reservation.ExpiresAt:O}.");

        return ServiceResult<Reservation>.Success(reservation);
    }

    public async Task<ServiceResult<Reservation>> FulfillReservationAsync(
        int reservationId,
        int pharmacyId,
        string pickupCode,
        string actorUserId,
        string actorEmail)
    {
        var reservation = await _context.Reservations
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.PharmacyId == pharmacyId);

        if (reservation is null)
        {
            return ServiceResult<Reservation>.Failure("Reservation not found for this pharmacy.");
        }

        if (reservation.Status != ReservationStatus.Confirmed)
        {
            return ServiceResult<Reservation>.Failure(
                $"Only confirmed reservations can be fulfilled (current status: {reservation.Status}).");
        }

        if (string.IsNullOrWhiteSpace(pickupCode)
            || !string.Equals(reservation.PickupCode, pickupCode.Trim(), StringComparison.Ordinal))
        {
            return ServiceResult<Reservation>.Failure("Invalid pickup code.");
        }

        reservation.Status = ReservationStatus.Fulfilled;
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            actorUserId,
            actorEmail,
            "ReservationFulfilled",
            "Reservation",
            reservation.Id.ToString(),
            $"Fulfilled reservation #{reservation.Id} for Pharmacy #{pharmacyId}, Medicine #{reservation.MedicineId}, Quantity={reservation.Quantity}.");

        await _trustService.RecalculatePharmacyScoresAsync(pharmacyId);

        return ServiceResult<Reservation>.Success(reservation);
    }

    public async Task<ServiceResult<Reservation>> CancelReservationAsync(
        int reservationId,
        string actorUserId,
        string actorEmail,
        bool cancelledByPharmacy,
        string? reason)
    {
        if (cancelledByPharmacy && string.IsNullOrWhiteSpace(reason))
        {
            return ServiceResult<Reservation>.Failure(
                "A cancellation reason is required when cancelled by the pharmacy.");
        }

        var result = await _context.ExecuteRetryableAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var reservation = await _context.Reservations
                .FirstOrDefaultAsync(r => r.Id == reservationId);

            if (reservation is null)
            {
                return ServiceResult<Reservation>.Failure("Reservation not found.");
            }

            if (reservation.Status != ReservationStatus.PendingConfirmation
                && reservation.Status != ReservationStatus.Confirmed)
            {
                return ServiceResult<Reservation>.Failure(
                    $"Reservation cannot be cancelled in its current state ({reservation.Status}).");
            }

            // Atomically restore reserved units back to inventory.
            await _context.InventoryRecords
                .Where(i => i.PharmacyId == reservation.PharmacyId && i.MedicineId == reservation.MedicineId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(i => i.Quantity, i => i.Quantity + reservation.Quantity));

            var inventoryRecord = await _context.InventoryRecords
                .FirstOrDefaultAsync(i => i.PharmacyId == reservation.PharmacyId && i.MedicineId == reservation.MedicineId);

            if (inventoryRecord is not null && !inventoryRecord.IsUnderReview)
            {
                inventoryRecord.Status = _inventoryService.DeriveStatus(
                    inventoryRecord.Quantity,
                    inventoryRecord.LowStockThreshold);
            }

            reservation.Status = cancelledByPharmacy
                ? ReservationStatus.CancelledByPharmacy
                : ReservationStatus.CancelledByUser;

            var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            reservation.CancelReason = trimmedReason is not null && trimmedReason.Length > 300
                ? trimmedReason[..300]
                : trimmedReason;

            await _context.SaveChangesAsync();

            var action = cancelledByPharmacy
                ? "ReservationCancelledByPharmacy"
                : "ReservationCancelledByUser";

            await _auditService.LogAsync(
                actorUserId,
                actorEmail,
                action,
                "Reservation",
                reservation.Id.ToString(),
                $"Cancelled reservation #{reservation.Id} ({action}) for Pharmacy #{reservation.PharmacyId}. Restored {reservation.Quantity} unit(s). Reason: {reservation.CancelReason ?? "None"}.");

            await transaction.CommitAsync();
            return ServiceResult<Reservation>.Success(reservation);
        });

        if (!result.Succeeded)
        {
            return result;
        }

        await _trustService.RecalculatePharmacyScoresAsync(result.Data!.PharmacyId);

        return result;
    }

    public async Task<int> ExpireOverdueReservationsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var overdueItems = await _context.Reservations
            .AsNoTracking()
            .Where(r => (r.Status == ReservationStatus.PendingConfirmation
                         || r.Status == ReservationStatus.Confirmed)
                        && r.ExpiresAt <= now)
            .Select(r => new { r.Id, r.PharmacyId, r.MedicineId, r.Quantity, r.Status })
            .ToListAsync(cancellationToken);

        if (overdueItems.Count == 0)
        {
            return 0;
        }

        var (expiredCount, affectedPharmacyIds) = await _context.ExecuteRetryableAsync(
            async ct =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(ct);

                var count = 0;
                var pharmacyIds = new HashSet<int>();

                foreach (var item in overdueItems)
                {
                    var updatedRows = await _context.Reservations
                        .Where(r => r.Id == item.Id
                                 && (r.Status == ReservationStatus.PendingConfirmation
                                     || r.Status == ReservationStatus.Confirmed)
                                 && r.ExpiresAt <= now)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(r => r.Status, ReservationStatus.Expired), ct);

                    if (updatedRows == 0)
                    {
                        continue;
                    }

                    count++;
                    pharmacyIds.Add(item.PharmacyId);

                    await _context.InventoryRecords
                        .Where(i => i.PharmacyId == item.PharmacyId && i.MedicineId == item.MedicineId)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(i => i.Quantity, i => i.Quantity + item.Quantity), ct);

                    var inventoryRecord = await _context.InventoryRecords
                        .FirstOrDefaultAsync(i => i.PharmacyId == item.PharmacyId && i.MedicineId == item.MedicineId, ct);

                    if (inventoryRecord is not null)
                    {
                        await _context.Entry(inventoryRecord).ReloadAsync(ct);
                        if (!inventoryRecord.IsUnderReview)
                        {
                            inventoryRecord.Status = _inventoryService.DeriveStatus(
                                inventoryRecord.Quantity,
                                inventoryRecord.LowStockThreshold);
                        }
                    }

                    await _auditService.LogAsync(
                        actorUserId: null,
                        actorEmail: "System",
                        action: "ReservationExpired",
                        targetEntity: "Reservation",
                        targetId: item.Id.ToString(),
                        details: $"Auto-expired overdue reservation #{item.Id} (was {item.Status}) for Pharmacy #{item.PharmacyId}, Medicine #{item.MedicineId}. Restored {item.Quantity} unit(s) to inventory.");
                }

                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                return (count, pharmacyIds);
            },
            cancellationToken);

        foreach (var pharmacyId in affectedPharmacyIds)
        {
            await _trustService.RecalculatePharmacyScoresAsync(pharmacyId);
        }

        return expiredCount;
    }
}
