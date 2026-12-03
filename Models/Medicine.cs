using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class Medicine
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string NameEn { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string NameAr { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string GenericName { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string Strength { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string DosageForm { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string PackageSize { get; set; } = string.Empty;

    public PrescriptionType PrescriptionType { get; set; } = PrescriptionType.OTC;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public ICollection<InventoryRecord> InventoryRecords { get; set; } = new List<InventoryRecord>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<AvailabilityConfirmation> AvailabilityConfirmations { get; set; } = new List<AvailabilityConfirmation>();
    public ICollection<InconsistencyIncident> InconsistencyIncidents { get; set; } = new List<InconsistencyIncident>();
}
