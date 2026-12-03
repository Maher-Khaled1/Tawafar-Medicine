using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Implements Tawafar Haversine distance, effective status/freshness derivation, and Search Rank Score.
/// </summary>
public sealed class RankingService : IRankingService
{
    private const double EarthRadiusKm = 6371.0;
    private const double MaxDistanceKm = 10.0;
    private const double NeutralReliabilityScore = 65.0;
    private const int MinInteractionsForCustomReliability = 10;

    public double CalculateDistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLng = DegreesToRadians(lng2 - lng1);

        var radLat1 = DegreesToRadians(lat1);
        var radLat2 = DegreesToRadians(lat2);

        var sinHalfLat = Math.Sin(dLat / 2.0);
        var sinHalfLng = Math.Sin(dLng / 2.0);

        var a = (sinHalfLat * sinHalfLat) +
                (Math.Cos(radLat1) * Math.Cos(radLat2) * sinHalfLng * sinHalfLng);
        a = Math.Clamp(a, 0.0, 1.0);

        var c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));
        return Math.Round(EarthRadiusKm * c, 3);
    }

    public InventoryEffectiveState GetEffectiveState(InventoryRecord record, DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(record);

        var now = utcNow ?? DateTime.UtcNow;
        var referenceTimestamp = record.LastVerified.HasValue && record.LastVerified.Value > record.LastUpdated
            ? record.LastVerified.Value
            : record.LastUpdated;

        var age = now - referenceTimestamp;
        if (age < TimeSpan.Zero)
        {
            age = TimeSpan.Zero;
        }

        var freshnessLabel = GetFreshnessLabel(age);
        var freshnessText = FormatHumanReadableAge(age);

        if (record.IsUnderReview)
        {
            return new InventoryEffectiveState(
                AvailabilityStatus.Unknown,
                "Under inconsistency review",
                freshnessLabel,
                freshnessText,
                age,
                referenceTimestamp);
        }

        if (age > TimeSpan.FromHours(48))
        {
            return new InventoryEffectiveState(
                AvailabilityStatus.Unknown,
                "No recent update",
                freshnessLabel,
                freshnessText,
                age,
                referenceTimestamp);
        }

        var derivedStatus = DeriveStatus(record.Quantity, record.LowStockThreshold);
        return new InventoryEffectiveState(
            derivedStatus,
            null,
            freshnessLabel,
            freshnessText,
            age,
            referenceTimestamp);
    }

    public double CalculateSearchRankScore(
        double distanceKm,
        Pharmacy pharmacy,
        AvailabilityStatus effectiveStatus,
        TimeSpan age)
    {
        ArgumentNullException.ThrowIfNull(pharmacy);

        var (total, _, _, _, _) = ComputeScores(distanceKm, pharmacy, effectiveStatus, age);
        return total;
    }

    public SearchRankResult CalculateSearchRank(
        double distanceKm,
        Pharmacy pharmacy,
        InventoryRecord record,
        DateTime? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(pharmacy);
        ArgumentNullException.ThrowIfNull(record);

        var effectiveState = GetEffectiveState(record, utcNow);
        var (total, distanceScore, reliabilityScore, freshnessScore, stockStatusScore) =
            ComputeScores(distanceKm, pharmacy, effectiveState.EffectiveStatus, effectiveState.Age);

        return new SearchRankResult(
            total,
            distanceScore,
            reliabilityScore,
            freshnessScore,
            stockStatusScore,
            distanceKm,
            effectiveState);
    }

    private static (double Total, double Distance, double Reliability, double Freshness, double StockStatus)
        ComputeScores(double distanceKm, Pharmacy pharmacy, AvailabilityStatus effectiveStatus, TimeSpan age)
    {
        var distanceScore = ComputeDistanceScore(distanceKm);
        var reliabilityScore = pharmacy.ValidInteractionCount < MinInteractionsForCustomReliability
            ? NeutralReliabilityScore
            : Math.Clamp(pharmacy.ReliabilityScore, 0.0, 100.0);
        var freshnessScore = ComputeFreshnessScore(age);
        var stockStatusScore = ComputeStockStatusScore(effectiveStatus);

        var total = (distanceScore * 0.35)
                  + (reliabilityScore * 0.30)
                  + (freshnessScore * 0.20)
                  + (stockStatusScore * 0.15);

        return (
            Math.Round(Math.Clamp(total, 0.0, 100.0), 2),
            Math.Round(distanceScore, 2),
            Math.Round(reliabilityScore, 2),
            freshnessScore,
            stockStatusScore);
    }

    private static double ComputeDistanceScore(double distanceKm)
    {
        if (distanceKm <= 0.0)
        {
            return 100.0;
        }

        if (distanceKm >= MaxDistanceKm)
        {
            return 0.0;
        }

        return (1.0 - (distanceKm / MaxDistanceKm)) * 100.0;
    }

    private static double ComputeFreshnessScore(TimeSpan age)
    {
        var hours = age.TotalHours;
        if (hours < 1.0)
        {
            return 100.0;
        }

        if (hours <= 6.0)
        {
            return 80.0;
        }

        if (hours <= 24.0)
        {
            return 50.0;
        }

        return 10.0;
    }

    private static double ComputeStockStatusScore(AvailabilityStatus status) => status switch
    {
        AvailabilityStatus.Available => 100.0,
        AvailabilityStatus.LowStock => 60.0,
        AvailabilityStatus.Unknown => 10.0,
        AvailabilityStatus.OutOfStock => 0.0,
        _ => 0.0
    };

    private static AvailabilityStatus DeriveStatus(int quantity, int lowStockThreshold)
    {
        if (quantity <= 0)
        {
            return AvailabilityStatus.OutOfStock;
        }

        return quantity <= lowStockThreshold
            ? AvailabilityStatus.LowStock
            : AvailabilityStatus.Available;
    }

    private static string GetFreshnessLabel(TimeSpan age)
    {
        var hours = age.TotalHours;
        if (hours <= 24.0)
        {
            return "Fresh";
        }

        if (hours <= 48.0)
        {
            return "Stale";
        }

        return "Unknown";
    }

    private static string FormatHumanReadableAge(TimeSpan age)
    {
        if (age.TotalMinutes < 1.0)
        {
            return "Updated just now";
        }

        if (age.TotalMinutes < 60.0)
        {
            var minutes = (int)age.TotalMinutes;
            return $"Updated {minutes} min ago";
        }

        if (age.TotalHours < 48.0)
        {
            var hours = (int)age.TotalHours;
            return hours == 1 ? "Updated 1 hour ago" : $"Updated {hours} hours ago";
        }

        var days = (int)age.TotalDays;
        return days == 1 ? "Updated 1 day ago" : $"Updated {days} days ago";
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
}
