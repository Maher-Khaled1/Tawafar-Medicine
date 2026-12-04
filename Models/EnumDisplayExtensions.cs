namespace Tawafar_v1.Models;

/// <summary>
/// Provides human-readable display labels for domain status enums.
/// </summary>
public static class EnumDisplayExtensions
{
    public static string ToDisplayName(this VerificationStatus status) => status switch
    {
        VerificationStatus.PendingReview => "Pending Review",
        VerificationStatus.Verified => "Verified",
        VerificationStatus.Rejected => "Rejected",
        VerificationStatus.Suspended => "Suspended",
        _ => status.ToString()
    };

    public static string ToDisplayName(this ReservationStatus status) => status switch
    {
        ReservationStatus.PendingConfirmation => "Pending Confirmation",
        ReservationStatus.Confirmed => "Confirmed",
        ReservationStatus.Fulfilled => "Fulfilled",
        ReservationStatus.CancelledByUser => "Cancelled by User",
        ReservationStatus.CancelledByPharmacy => "Cancelled by Pharmacy",
        ReservationStatus.Expired => "Expired",
        _ => status.ToString()
    };

    public static string ToDisplayName(this AvailabilityStatus status) => status switch
    {
        AvailabilityStatus.Available => "Available",
        AvailabilityStatus.LowStock => "Low Stock",
        AvailabilityStatus.OutOfStock => "Out of Stock",
        AvailabilityStatus.Unknown => "Unknown",
        _ => status.ToString()
    };

    public static string ToDisplayName(this PrescriptionType type) => type switch
    {
        PrescriptionType.OTC => "OTC",
        PrescriptionType.PrescriptionOnly => "Prescription Only",
        PrescriptionType.Controlled => "Controlled",
        _ => type.ToString()
    };

    public static string ToDisplayName(this IncidentState state) => state switch
    {
        IncidentState.Open => "Open",
        IncidentState.Resolved => "Resolved",
        IncidentState.Escalated => "Escalated",
        IncidentState.Dismissed => "Dismissed",
        _ => state.ToString()
    };
}
