using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class InventoryRecord
{
    public int Id { get; set; }

    public int PharmacyId { get; set; }
    public Pharmacy Pharmacy { get; set; } = null!;

    public int MedicineId { get; set; }
    public Medicine Medicine { get; set; } = null!;

    public int Quantity { get; set; }

    public int LowStockThreshold { get; set; } = 5;

    public AvailabilityStatus Status { get; set; } = AvailabilityStatus.Available;

    [MaxLength(250)]
    public string? UnknownReason { get; set; }

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    public DateTime? LastVerified { get; set; }

    public bool IsUnderReview { get; set; }
}
