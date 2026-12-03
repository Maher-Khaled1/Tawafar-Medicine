using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Manages pharmacy inventory status derivation, stock updates, and stock confirmations.
/// </summary>
public interface IInventoryService
{
    AvailabilityStatus DeriveStatus(int quantity, int lowStockThreshold = 5);

    Task<ServiceResult<InventoryRecord>> UpsertInventoryAsync(
        int pharmacyId,
        int medicineId,
        int quantity,
        int lowStockThreshold,
        string actorUserId,
        string actorEmail);

    Task<ServiceResult<int>> ConfirmInventoryAsync(
        int pharmacyId,
        int? inventoryRecordId,
        string actorUserId,
        string actorEmail);
}
