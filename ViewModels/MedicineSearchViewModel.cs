using Tawafar_v1.Models;

namespace Tawafar_v1.ViewModels;

public sealed record CategoryOptionViewModel(int Id, string NameEn, string NameAr);

public sealed record AreaLocationOptionViewModel(
    string Key,
    string Label,
    string Governorate,
    double Latitude,
    double Longitude);

public sealed class MedicineSearchResultItemViewModel
{
    public int MedicineId { get; init; }
    public string MedicineNameEn { get; init; } = string.Empty;
    public string MedicineNameAr { get; init; } = string.Empty;
    public string GenericName { get; init; } = string.Empty;
    public string Strength { get; init; } = string.Empty;
    public string DosageForm { get; init; } = string.Empty;
    public string PackageSize { get; init; } = string.Empty;
    public string CategoryNameEn { get; init; } = string.Empty;
    public PrescriptionType PrescriptionType { get; init; }

    public int PharmacyId { get; init; }
    public string PharmacyName { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Governorate { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public double PharmacyLatitude { get; init; }
    public double PharmacyLongitude { get; init; }
    public bool IsOpenNow { get; init; }
    public string OpeningHoursText { get; init; } = string.Empty;

    public double ReliabilityScore { get; init; }
    public bool IsNewPharmacy { get; init; }

    public AvailabilityStatus EffectiveStatus { get; init; }
    public string? UnknownReason { get; init; }
    public string FreshnessLabel { get; init; } = string.Empty;
    public string FreshnessText { get; init; } = string.Empty;

    public double DistanceKm { get; init; }
    public double TotalScore { get; init; }
    public double DistanceScore { get; init; }
    public double ReliabilityScoreComponent { get; init; }
    public double FreshnessScore { get; init; }
    public double StockStatusScore { get; init; }

    public bool IsControlled => PrescriptionType == PrescriptionType.Controlled;

    public bool CanReserve =>
        !IsControlled
        && IsOpenNow
        && (EffectiveStatus == AvailabilityStatus.Available
            || EffectiveStatus == AvailabilityStatus.LowStock);
}

public sealed class MedicineSearchPageViewModel
{
    public string? Query { get; init; }
    public int? CategoryId { get; init; }
    public bool ShowOutOfStock { get; init; }
    public string SelectedArea { get; init; } = "nasr-city";
    public double? UserLatitude { get; init; }
    public double? UserLongitude { get; init; }
    public bool UsingDeviceLocation { get; init; }
    public double MapCenterLatitude { get; init; }
    public double MapCenterLongitude { get; init; }
    public string ActiveLocationLabel { get; init; } = string.Empty;

    public IReadOnlyList<CategoryOptionViewModel> Categories { get; init; } = [];
    public IReadOnlyList<AreaLocationOptionViewModel> AreaOptions { get; init; } = [];
    public IReadOnlyList<MedicineSearchResultItemViewModel> Results { get; init; } = [];
    public int TotalMatches => Results.Count;
}
