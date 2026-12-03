using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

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
}
