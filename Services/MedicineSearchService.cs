using Microsoft.EntityFrameworkCore;
using Tawafar_v1.Data;
using Tawafar_v1.Models;
using Tawafar_v1.ViewModels;

namespace Tawafar_v1.Services;

/// <summary>
/// Queries verified pharmacy inventory and ranks results using IRankingService.
/// </summary>
public sealed class MedicineSearchService(
    ApplicationDbContext context,
    IRankingService rankingService) : IMedicineSearchService
{
    private const int MinInteractionsForCustomReliability = 10;
    private const string DefaultAreaKey = "nasr-city";
    private const string CustomAreaKey = "custom";

    private static readonly IReadOnlyList<AreaLocationOptionViewModel> PresetAreas =
    [
        new("nasr-city", "Nasr City", "Cairo", 30.0561, 31.3301),
        new("maadi", "Maadi", "Cairo", 29.9602, 31.2569),
        new("heliopolis", "Heliopolis", "Cairo", 30.0875, 31.3292),
        new("shubra", "Shubra El-Kheima", "Qalyubia", 30.1286, 31.2422),
        new("qaha", "Qaha", "Qalyubia", 30.2833, 31.2000),
        new("benha", "Benha", "Qalyubia", 30.4660, 31.1848)
    ];

    private readonly ApplicationDbContext _context = context;
    private readonly IRankingService _rankingService = rankingService;

    public async Task<MedicineSearchPageViewModel> SearchAsync(
        string? query,
        int? categoryId,
        bool showOutOfStock,
        string? area,
        double? userLatitude,
        double? userLongitude,
        CancellationToken cancellationToken = default)
    {
        var trimmedQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim();

        var (resolvedAreaKey, refLat, refLng, usingDeviceLocation, locationLabel) =
            ResolveLocation(area, userLatitude, userLongitude);

        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.NameEn)
            .Select(c => new CategoryOptionViewModel(c.Id, c.NameEn, c.NameAr))
            .ToListAsync(cancellationToken);

        var inventoryQuery = _context.InventoryRecords
            .AsNoTracking()
            .Include(i => i.Pharmacy)
            .Include(i => i.Medicine)
                .ThenInclude(m => m.Category)
            .Where(i => i.Pharmacy.VerificationStatus == VerificationStatus.Verified
                     && i.Medicine.IsActive);

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            inventoryQuery = inventoryQuery.Where(i => i.Medicine.CategoryId == categoryId.Value);
        }

        if (trimmedQuery is not null)
        {
            inventoryQuery = inventoryQuery.Where(i =>
                i.Medicine.NameEn.Contains(trimmedQuery)
                || i.Medicine.NameAr.Contains(trimmedQuery)
                || i.Medicine.GenericName.Contains(trimmedQuery));
        }

        var records = await inventoryQuery.ToListAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;
        var egyptLocalTime = EgyptTimeHelper.GetEgyptLocalTimeOfDay(utcNow);

        var rankedItems = new List<MedicineSearchResultItemViewModel>(records.Count);

        foreach (var record in records)
        {
            var pharmacy = record.Pharmacy;
            var medicine = record.Medicine;

            var distanceKm = _rankingService.CalculateDistanceKm(
                refLat,
                refLng,
                pharmacy.Latitude,
                pharmacy.Longitude);

            var rank = _rankingService.CalculateSearchRank(distanceKm, pharmacy, record, utcNow);
            var effectiveState = rank.EffectiveState;

            if (!showOutOfStock && effectiveState.EffectiveStatus == AvailabilityStatus.OutOfStock)
            {
                continue;
            }

            var unknownReason = effectiveState.EffectiveStatus == AvailabilityStatus.Unknown
                ? (effectiveState.StatusReason ?? record.UnknownReason ?? "Availability unverified")
                : null;

            rankedItems.Add(new MedicineSearchResultItemViewModel
            {
                MedicineId = medicine.Id,
                MedicineNameEn = medicine.NameEn,
                MedicineNameAr = medicine.NameAr,
                GenericName = medicine.GenericName,
                Strength = medicine.Strength,
                DosageForm = medicine.DosageForm,
                PackageSize = medicine.PackageSize,
                CategoryNameEn = medicine.Category.NameEn,
                PrescriptionType = medicine.PrescriptionType,
                PharmacyId = pharmacy.Id,
                PharmacyName = pharmacy.Name,
                District = pharmacy.District,
                Governorate = pharmacy.Governorate,
                Address = pharmacy.Address,
                Phone = pharmacy.Phone,
                PharmacyLatitude = pharmacy.Latitude,
                PharmacyLongitude = pharmacy.Longitude,
                IsOpenNow = EgyptTimeHelper.IsOpenNow(pharmacy.OpeningTime, pharmacy.ClosingTime, egyptLocalTime),
                OpeningHoursText = EgyptTimeHelper.FormatHoursRange(pharmacy.OpeningTime, pharmacy.ClosingTime),
                ReliabilityScore = rank.ReliabilityScore,
                IsNewPharmacy = pharmacy.ValidInteractionCount < MinInteractionsForCustomReliability,
                EffectiveStatus = effectiveState.EffectiveStatus,
                UnknownReason = unknownReason,
                FreshnessLabel = effectiveState.FreshnessLabel,
                FreshnessText = effectiveState.FreshnessText,
                DistanceKm = Math.Round(rank.DistanceKm, 2),
                TotalScore = rank.TotalScore,
                DistanceScore = rank.DistanceScore,
                ReliabilityScoreComponent = rank.ReliabilityScore,
                FreshnessScore = rank.FreshnessScore,
                StockStatusScore = rank.StockStatusScore
            });
        }

        var orderedResults = rankedItems
            .OrderByDescending(r => r.TotalScore)
            .ThenBy(r => r.DistanceKm)
            .ThenBy(r => r.PharmacyName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new MedicineSearchPageViewModel
        {
            Query = trimmedQuery,
            CategoryId = categoryId,
            ShowOutOfStock = showOutOfStock,
            SelectedArea = resolvedAreaKey,
            UserLatitude = usingDeviceLocation ? refLat : null,
            UserLongitude = usingDeviceLocation ? refLng : null,
            UsingDeviceLocation = usingDeviceLocation,
            MapCenterLatitude = refLat,
            MapCenterLongitude = refLng,
            ActiveLocationLabel = locationLabel,
            Categories = categories,
            AreaOptions = PresetAreas,
            Results = orderedResults
        };
    }

    private static (string AreaKey, double Lat, double Lng, bool UsingDeviceLocation, string Label) ResolveLocation(
        string? area,
        double? userLatitude,
        double? userLongitude)
    {
        if (string.Equals(area, CustomAreaKey, StringComparison.OrdinalIgnoreCase)
            && IsValidCoordinate(userLatitude, -90.0, 90.0)
            && IsValidCoordinate(userLongitude, -180.0, 180.0))
        {
            var lat = Math.Round(userLatitude!.Value, 5);
            var lng = Math.Round(userLongitude!.Value, 5);
            return (CustomAreaKey, lat, lng, true, $"Your GPS Location ({lat:F4}, {lng:F4})");
        }

        var preset = PresetAreas.FirstOrDefault(a =>
            string.Equals(a.Key, area, StringComparison.OrdinalIgnoreCase))
            ?? PresetAreas.First(a => a.Key == DefaultAreaKey);

        return (preset.Key, preset.Latitude, preset.Longitude, false, $"{preset.Label}, {preset.Governorate}");
    }

    private static bool IsValidCoordinate(double? value, double min, double max) =>
        value.HasValue
        && !double.IsNaN(value.Value)
        && !double.IsInfinity(value.Value)
        && value.Value >= min
        && value.Value <= max;
}
