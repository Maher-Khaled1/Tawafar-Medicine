using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class Pharmacy
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Governorate { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string District { get; set; } = string.Empty;

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    [Required]
    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    public TimeSpan OpeningTime { get; set; }

    public TimeSpan ClosingTime { get; set; }

    [Required]
    [MaxLength(80)]
    public string LicenseNumber { get; set; } = string.Empty;

    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.PendingReview;

    [Required]
    public string OwnerUserId { get; set; } = string.Empty;
    public ApplicationUser OwnerUser { get; set; } = null!;

    public double ReliabilityScore { get; set; } = 65.0;

    public double InventoryAccuracyScore { get; set; } = 65.0;

    public int ValidInteractionCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<InventoryRecord> InventoryRecords { get; set; } = new List<InventoryRecord>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<AvailabilityConfirmation> AvailabilityConfirmations { get; set; } = new List<AvailabilityConfirmation>();
    public ICollection<InconsistencyIncident> InconsistencyIncidents { get; set; } = new List<InconsistencyIncident>();
}
