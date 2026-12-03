using System.ComponentModel.DataAnnotations;

namespace Tawafar_v1.Models;

public class AuditLog
{
    public int Id { get; set; }

    [MaxLength(450)]
    public string? ActorUserId { get; set; }
    public ApplicationUser? ActorUser { get; set; }

    [MaxLength(256)]
    public string? ActorEmail { get; set; }

    [Required]
    [MaxLength(120)]
    public string Action { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string TargetEntity { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string TargetId { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Details { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
