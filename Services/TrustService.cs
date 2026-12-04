using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements crowdsourced stock verification, inconsistency detection/escalation, and reliability score calculation.
/// </summary>
public sealed class TrustService(
    ApplicationDbContext context,
    IAuditService auditService) : ITrustService
{
    private const double NeutralScore = 65.0;
    private const double CustomerRatingsBaseline = 85.0;
    private const int MinConfirmationsForAccuracy = 5;
    private const int MinInteractionsForCustomReliability = 10;

    private readonly ApplicationDbContext _context = context;
    private readonly IAuditService _auditService = auditService;

    public async Task<ServiceResult<AvailabilityConfirmation>> SubmitConfirmationAsync(
        string userId,
        int pharmacyId,
        int medicineId,
        ConfirmationResult result)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return ServiceResult<AvailabilityConfirmation>.Failure("User ID is required.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return ServiceResult<AvailabilityConfirmation>.Failure("User not found.");
        }

        var pharmacyExists = await _context.Pharmacies.AnyAsync(p => p.Id == pharmacyId);
        if (!pharmacyExists)
        {
            return ServiceResult<AvailabilityConfirmation>.Failure("Pharmacy not found.");
        }

        var medicineExists = await _context.Medicines.AnyAsync(m => m.Id == medicineId);
        if (!medicineExists)
        {
            return ServiceResult<AvailabilityConfirmation>.Failure("Medicine not found.");
        }

        var now = DateTime.UtcNow;
        var cooldownCutoff = now.AddHours(-24);

        var alreadyConfirmedRecently = await _context.AvailabilityConfirmations
            .AnyAsync(c => c.UserId == userId
                        && c.PharmacyId == pharmacyId
                        && c.MedicineId == medicineId
                        && c.CreatedAt >= cooldownCutoff);

        if (alreadyConfirmedRecently)
        {
            return ServiceResult<AvailabilityConfirmation>.Failure(
                "You can submit at most one confirmation per medicine per pharmacy every 24 hours.");
        }

        var confirmation = new AvailabilityConfirmation
        {
            UserId = userId,
            PharmacyId = pharmacyId,
            MedicineId = medicineId,
            Result = result,
            CredibilityWeight = user.CredibilityWeight > 0.0 ? user.CredibilityWeight : 1.0,
            CreatedAt = now
        };

        _context.AvailabilityConfirmations.Add(confirmation);
        await _context.SaveChangesAsync();

        if (result == ConfirmationResult.OutOfStock)
        {
            await EvaluateInconsistencyAsync(user, pharmacyId, medicineId, now);
        }

        await RecalculatePharmacyScoresAsync(pharmacyId);

        return ServiceResult<AvailabilityConfirmation>.Success(confirmation);
    }

    public async Task RecalculatePharmacyScoresAsync(int pharmacyId)
    {
        var pharmacy = await _context.Pharmacies.FirstOrDefaultAsync(p => p.Id == pharmacyId);
        if (pharmacy is null)
        {
            return;
        }

        var breakdown = await ComputeBreakdownAsync(pharmacyId, CancellationToken.None);

        pharmacy.InventoryAccuracyScore = breakdown.InventoryAccuracy;
        pharmacy.ValidInteractionCount = breakdown.ValidInteractionCount;
        pharmacy.ReliabilityScore = breakdown.ReliabilityScore;

        await _context.SaveChangesAsync();
    }

    public async Task<ReliabilityBreakdown?> GetReliabilityBreakdownAsync(
        int pharmacyId,
        CancellationToken cancellationToken = default)
    {
        var pharmacy = await _context.Pharmacies
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == pharmacyId, cancellationToken);

        if (pharmacy is null)
        {
            return null;
        }

        return await ComputeBreakdownAsync(pharmacyId, cancellationToken);
    }

    private async Task<ReliabilityBreakdown> ComputeBreakdownAsync(
        int pharmacyId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var cutoff14Days = now.AddDays(-14);

        // Inventory Accuracy (40%): last 14 days, up to 30 most recent confirmations.
        var recentConfirmations = await _context.AvailabilityConfirmations
            .AsNoTracking()
            .Where(c => c.PharmacyId == pharmacyId && c.CreatedAt >= cutoff14Days)
            .OrderByDescending(c => c.CreatedAt)
            .Take(30)
            .ToListAsync(cancellationToken);

        double inventoryAccuracy;
        if (recentConfirmations.Count < MinConfirmationsForAccuracy)
        {
            inventoryAccuracy = NeutralScore;
        }
        else
        {
            var totalWeight = recentConfirmations.Sum(c => c.CredibilityWeight > 0.0 ? c.CredibilityWeight : 1.0);
            var accurateWeight = recentConfirmations
                .Where(c => c.Result == ConfirmationResult.Available)
                .Sum(c => c.CredibilityWeight > 0.0 ? c.CredibilityWeight : 1.0);

            inventoryAccuracy = totalWeight > 0.0
                ? (accurateWeight / totalWeight) * 100.0
                : NeutralScore;
        }

        // Reservation Fulfillment (25%) & Non-Cancellation (15%): pharmacy-accountable terminal reservations.
        var reservationCounts = await _context.Reservations
            .AsNoTracking()
            .Where(r => r.PharmacyId == pharmacyId
                     && (r.Status == ReservationStatus.Fulfilled
                         || r.Status == ReservationStatus.CancelledByPharmacy
                         || r.Status == ReservationStatus.Expired))
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var fulfilledCount = reservationCounts.FirstOrDefault(x => x.Status == ReservationStatus.Fulfilled)?.Count ?? 0;
        var cancelledByPharmacyCount = reservationCounts.FirstOrDefault(x => x.Status == ReservationStatus.CancelledByPharmacy)?.Count ?? 0;
        var expiredCount = reservationCounts.FirstOrDefault(x => x.Status == ReservationStatus.Expired)?.Count ?? 0;
        var accountableTotal = fulfilledCount + cancelledByPharmacyCount + expiredCount;

        var fulfillmentRate = accountableTotal == 0
            ? NeutralScore
            : ((double)fulfilledCount / accountableTotal) * 100.0;

        var nonCancellationRate = accountableTotal == 0
            ? NeutralScore
            : ((double)(accountableTotal - cancelledByPharmacyCount) / accountableTotal) * 100.0;

        // Update Activity (10%): 100 if updated/verified within 24h, 50 within 72h, else 0.
        var latestInventoryActivity = await _context.InventoryRecords
            .AsNoTracking()
            .Where(i => i.PharmacyId == pharmacyId)
            .Select(i => i.LastVerified.HasValue && i.LastVerified.Value > i.LastUpdated
                ? (DateTime?)i.LastVerified.Value
                : (DateTime?)i.LastUpdated)
            .MaxAsync(cancellationToken);

        double updateActivityScore = 0.0;
        if (latestInventoryActivity.HasValue)
        {
            var age = now - latestInventoryActivity.Value;
            if (age <= TimeSpan.FromHours(24))
            {
                updateActivityScore = 100.0;
            }
            else if (age <= TimeSpan.FromHours(72))
            {
                updateActivityScore = 50.0;
            }
        }

        // Total valid interactions: all confirmations + accountable reservations.
        var totalConfirmationsCount = await _context.AvailabilityConfirmations
            .AsNoTracking()
            .CountAsync(c => c.PharmacyId == pharmacyId, cancellationToken);
        var validInteractionCount = totalConfirmationsCount + accountableTotal;
        var isNewPharmacy = validInteractionCount < MinInteractionsForCustomReliability;

        var roundedAccuracy = Math.Round(Math.Clamp(inventoryAccuracy, 0.0, 100.0), 2);
        var roundedFulfillment = Math.Round(Math.Clamp(fulfillmentRate, 0.0, 100.0), 2);
        var roundedNonCancellation = Math.Round(Math.Clamp(nonCancellationRate, 0.0, 100.0), 2);
        var roundedUpdateActivity = Math.Round(Math.Clamp(updateActivityScore, 0.0, 100.0), 2);

        double reliabilityScore;
        if (isNewPharmacy)
        {
            reliabilityScore = NeutralScore;
        }
        else
        {
            var reliability =
                (inventoryAccuracy * 0.40) +
                (fulfillmentRate * 0.25) +
                (nonCancellationRate * 0.15) +
                (updateActivityScore * 0.10) +
                (CustomerRatingsBaseline * 0.10);

            reliabilityScore = Math.Round(Math.Clamp(reliability, 0.0, 100.0), 2);
        }

        return new ReliabilityBreakdown(
            reliabilityScore,
            roundedAccuracy,
            roundedFulfillment,
            roundedNonCancellation,
            roundedUpdateActivity,
            CustomerRatingsBaseline,
            validInteractionCount,
            isNewPharmacy);
    }

    private async Task EvaluateInconsistencyAsync(
        ApplicationUser reportingUser,
        int pharmacyId,
        int medicineId,
        DateTime now)
    {
        var inventoryRecord = await _context.InventoryRecords
            .FirstOrDefaultAsync(i => i.PharmacyId == pharmacyId && i.MedicineId == medicineId);

        if (inventoryRecord is null)
        {
            return;
        }

        var isContradictingTarget = inventoryRecord.Status == AvailabilityStatus.Available
                                 || inventoryRecord.Status == AvailabilityStatus.LowStock
                                 || inventoryRecord.IsUnderReview;

        if (!isContradictingTarget)
        {
            return;
        }

        var windowStart = now.AddHours(-12);
        var lastResolvedAt = await _context.InconsistencyIncidents
            .Where(i => i.PharmacyId == pharmacyId && i.MedicineId == medicineId && i.ResolvedAt != null)
            .MaxAsync(i => (DateTime?)i.ResolvedAt);

        if (lastResolvedAt.HasValue && lastResolvedAt.Value > windowStart)
        {
            windowStart = lastResolvedAt.Value;
        }

        var distinctOutOfStockUsers = await _context.AvailabilityConfirmations
            .Where(c => c.PharmacyId == pharmacyId
                     && c.MedicineId == medicineId
                     && c.Result == ConfirmationResult.OutOfStock
                     && c.CreatedAt >= windowStart)
            .Select(c => c.UserId)
            .Distinct()
            .CountAsync();

        if (distinctOutOfStockUsers < 2)
        {
            return;
        }

        var incident = await _context.InconsistencyIncidents
            .FirstOrDefaultAsync(i => i.PharmacyId == pharmacyId
                                   && i.MedicineId == medicineId
                                   && (i.State == IncidentState.Open || i.State == IncidentState.Escalated));

        if (distinctOutOfStockUsers == 2)
        {
            if (incident is null)
            {
                incident = new InconsistencyIncident
                {
                    PharmacyId = pharmacyId,
                    MedicineId = medicineId,
                    Level = 1,
                    State = IncidentState.Open,
                    ReportCount = distinctOutOfStockUsers,
                    CreatedAt = now
                };
                _context.InconsistencyIncidents.Add(incident);
            }
            else if (incident.State == IncidentState.Open)
            {
                incident.Level = 1;
                incident.ReportCount = distinctOutOfStockUsers;
            }

            await _context.SaveChangesAsync();
            return;
        }

        // 3+ distinct users -> Level 2 Escalated, flag InventoryRecord as UnderReview / Unknown.
        if (incident is null)
        {
            incident = new InconsistencyIncident
            {
                PharmacyId = pharmacyId,
                MedicineId = medicineId,
                Level = 2,
                State = IncidentState.Escalated,
                ReportCount = distinctOutOfStockUsers,
                CreatedAt = now
            };
            _context.InconsistencyIncidents.Add(incident);
        }
        else
        {
            incident.Level = 2;
            incident.State = IncidentState.Escalated;
            incident.ReportCount = distinctOutOfStockUsers;
        }

        inventoryRecord.IsUnderReview = true;
        inventoryRecord.Status = AvailabilityStatus.Unknown;
        inventoryRecord.UnknownReason = "Under inconsistency review";

        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            reportingUser.Id,
            reportingUser.Email,
            "InconsistencyEscalated",
            "InventoryRecord",
            inventoryRecord.Id.ToString(),
            $"Level 2 escalation (Incident #{incident.Id}) for Pharmacy #{pharmacyId}, Medicine #{medicineId} after {distinctOutOfStockUsers} distinct OutOfStock reports within 12 hours.");
    }
}
