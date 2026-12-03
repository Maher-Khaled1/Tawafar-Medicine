using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Effective availability status and freshness metadata derived for an inventory record.
/// </summary>
public sealed record InventoryEffectiveState(
    AvailabilityStatus EffectiveStatus,
    string? StatusReason,
    string FreshnessLabel,
    string FreshnessText,
    TimeSpan Age,
    DateTime ReferenceTimestamp);

/// <summary>
/// Search ranking score and component breakdown (0-100 scale).
/// </summary>
public sealed record SearchRankResult(
    double TotalScore,
    double DistanceScore,
    double ReliabilityScore,
    double FreshnessScore,
    double StockStatusScore,
    double DistanceKm,
    InventoryEffectiveState EffectiveState);

/// <summary>
/// Provides geographic distance, effective inventory state, freshness labels, and search ranking calculations.
/// </summary>
public interface IRankingService
{
    double CalculateDistanceKm(double lat1, double lng1, double lat2, double lng2);

    InventoryEffectiveState GetEffectiveState(InventoryRecord record, DateTime? utcNow = null);

    double CalculateSearchRankScore(
        double distanceKm,
        Pharmacy pharmacy,
        AvailabilityStatus effectiveStatus,
        TimeSpan age);

    SearchRankResult CalculateSearchRank(
        double distanceKm,
        Pharmacy pharmacy,
        InventoryRecord record,
        DateTime? utcNow = null);
}
