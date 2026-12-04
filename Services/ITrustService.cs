using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Reliability score and individual weighted component metrics for a pharmacy (0-100 scale).
/// </summary>
public sealed record ReliabilityBreakdown(
    double ReliabilityScore,
    double InventoryAccuracy,
    double FulfillmentRate,
    double NonCancellationRate,
    double UpdateActivityScore,
    double CustomerRatings,
    int ValidInteractionCount,
    bool IsNewPharmacy);

/// <summary>
/// Manages crowdsourced availability confirmations, inconsistency incident escalation, and pharmacy trust scoring.
/// </summary>
public interface ITrustService
{
    Task<ServiceResult<AvailabilityConfirmation>> SubmitConfirmationAsync(
        string userId,
        int pharmacyId,
        int medicineId,
        ConfirmationResult result);

    Task RecalculatePharmacyScoresAsync(int pharmacyId);

    Task<ReliabilityBreakdown?> GetReliabilityBreakdownAsync(
        int pharmacyId,
        CancellationToken cancellationToken = default);
}
