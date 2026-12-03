using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class Reservation
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public int PharmacyId { get; set; }
    public Pharmacy Pharmacy { get; set; } = null!;

    public int MedicineId { get; set; }
    public Medicine Medicine { get; set; } = null!;

    public int Quantity { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.PendingConfirmation;

    [MaxLength(10)]
    public string? PickupCode { get; set; }

    [MaxLength(300)]
    public string? CancelReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }
}
