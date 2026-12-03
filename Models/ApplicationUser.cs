using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Tawafar_v1.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Governorate { get; set; }

    [MaxLength(100)]
    public string? District { get; set; }

    public double CredibilityWeight { get; set; } = 1.0;

    public ICollection<Pharmacy> OwnedPharmacies { get; set; } = new List<Pharmacy>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<AvailabilityConfirmation> AvailabilityConfirmations { get; set; } = new List<AvailabilityConfirmation>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
