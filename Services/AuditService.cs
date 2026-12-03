using Tawafar_v1.Data;
using Tawafar_v1.Models;

namespace Tawafar_v1.Services;

/// <summary>
/// Inserts immutable entries into the <see cref="AuditLog"/> table.
/// </summary>
public sealed class AuditService(ApplicationDbContext context) : IAuditService
{
    private readonly ApplicationDbContext _context = context;

    public async Task LogAsync(
        string? actorUserId,
        string? actorEmail,
        string action,
        string targetEntity,
        string targetId,
        string details)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetEntity);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetId);

        var entry = new AuditLog
        {
            ActorUserId = Truncate(actorUserId, 450),
            ActorEmail = Truncate(actorEmail, 256),
            Action = Truncate(action.Trim(), 120)!,
            TargetEntity = Truncate(targetEntity.Trim(), 100)!,
            TargetId = Truncate(targetId.Trim(), 100)!,
            Details = Truncate(details, 1000),
            CreatedAt = DateTime.UtcNow
        };

        _context.AuditLogs.Add(entry);
        await _context.SaveChangesAsync();
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
