namespace Zen36.SharedKernel.Auditing;

public enum AuditAction
{
    Created,
    Modified,
    Deleted,
}

/// <summary>
/// One change to an <see cref="IAuditable"/> entity, written in the same transaction as the change, to the
/// owning module's own audit_log table. Old/new values are JSON with only the changed properties.
/// </summary>
public sealed class AuditLogEntry
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public string EntityType { get; init; } = string.Empty;

    public Guid EntityId { get; init; }

    public AuditAction Action { get; init; }

    public string ChangedBy { get; init; } = string.Empty;

    public DateTimeOffset ChangedAt { get; init; }

    public string? OldValues { get; init; }

    public string? NewValues { get; init; }

    /// <summary>Request trace id, to tie several changes to one request.</summary>
    public string? TraceId { get; init; }
}
