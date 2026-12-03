using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class AvailabilityConfirmation
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public int PharmacyId { get; set; }
    public Pharmacy Pharmacy { get; set; } = null!;

    public int MedicineId { get; set; }
    public Medicine Medicine { get; set; } = null!;

    public ConfirmationResult Result { get; set; }

    public double CredibilityWeight { get; set; } = 1.0;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
