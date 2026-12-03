using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Searches verified pharmacy inventory, evaluates availability/freshness, and ranks results.
/// </summary>
public interface IMedicineSearchService
{
    Task<MedicineSearchPageViewModel> SearchAsync(
        string? query,
        int? categoryId,
        bool showOutOfStock,
        string? area,
        double? userLatitude,
        double? userLongitude,
        CancellationToken cancellationToken = default);
}
