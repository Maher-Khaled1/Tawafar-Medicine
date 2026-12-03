namespace Tawafar_v1.Models;

public enum PrescriptionType
{
    OTC = 0,
    PrescriptionOnly = 1,
    Controlled = 2
}

public enum VerificationStatus
{
    PendingReview = 0,
    Verified = 1,
    Rejected = 2,
    Suspended = 3
}

public enum AvailabilityStatus
{
    Available = 0,
    LowStock = 1,
    OutOfStock = 2,
    Unknown = 3
}

public enum ReservationStatus
{
    PendingConfirmation = 0,
    Confirmed = 1,
    Fulfilled = 2,
    CancelledByUser = 3,
    CancelledByPharmacy = 4,
    Expired = 5
}

public enum ConfirmationResult
{
    Available = 0,
    OutOfStock = 1,
    Discrepancy = 2
}

public enum IncidentState
{
    Open = 0,
    Resolved = 1,
    Escalated = 2,
    Dismissed = 3
}
