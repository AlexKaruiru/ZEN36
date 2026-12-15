namespace Zen36.SharedKernel.Auditing;

/// <summary>
/// Marks an entity whose create/modify stamps are set automatically on save and whose every change is
/// written to the module's audit_log (old and new values). Services never set these by hand.
/// </summary>
public interface IAuditable
{
    string CreatedBy { get; }

    DateTimeOffset CreatedAt { get; }

    string? ModifiedBy { get; }

    DateTimeOffset? ModifiedAt { get; }
}

/// <summary>Delete becomes "mark as deleted" on save; deleted rows are hidden from queries by a global filter.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    string? DeletedBy { get; }

    DateTimeOffset? DeletedAt { get; }
}
