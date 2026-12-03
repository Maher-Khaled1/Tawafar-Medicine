namespace Tawafar_v1.Models;

public class InconsistencyIncident
{
    public int Id { get; set; }

    public int PharmacyId { get; set; }
    public Pharmacy Pharmacy { get; set; } = null!;

    public int MedicineId { get; set; }
    public Medicine Medicine { get; set; } = null!;

    public int Level { get; set; } = 1;

    public IncidentState State { get; set; } = IncidentState.Open;

    public int ReportCount { get; set; } = 1;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }
}
