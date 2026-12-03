namespace Tawafar_v1.Services;

/// <summary>
/// Persists immutable audit trail records for sensitive system and business state changes.
/// </summary>
public interface IAuditService
{
    Task LogAsync(
        string? actorUserId,
        string? actorEmail,
        string action,
        string targetEntity,
        string targetId,
        string details);
}
