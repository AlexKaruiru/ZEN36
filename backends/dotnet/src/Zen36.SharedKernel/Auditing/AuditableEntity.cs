namespace Zen36.SharedKernel.Auditing;

/// <summary>Rung 2: Id + who created / last modified it, and when. Stamped by the save interceptor.</summary>
public abstract class AuditableEntity : Entity, IAuditable
{
    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public string? ModifiedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    /// <summary>The user who last changed the record in any way, deciding on it included.</summary>
    public string LastChangedBy => ModifiedBy ?? CreatedBy;
}

/// <summary>Rung 3: audit stamps + soft delete.</summary>
public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletable
{
    public bool IsDeleted { get; private set; }

    public string? DeletedBy { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>
    /// Default delete rule: only the creator may delete, unless they hold <paramref name="bypassPermission"/>.
    /// Entities add their own "in use" checks on top.
    /// </summary>
    public virtual Result EnsureCanDelete(ICurrentUser user, string bypassPermission = AuditPermissions.BypassOwnerDelete)
    {
        if (user.HasPermission(bypassPermission))
        {
            return Result.Success();
        }

        return string.Equals(CreatedBy, user.UserName, StringComparison.OrdinalIgnoreCase)
            ? Result.Success()
            : AuditErrors.NotOwner;
    }
}

public static class AuditPermissions
{
    /// <summary>A senior role that may delete records created by others.</summary>
    public const string BypassOwnerDelete = "core.records.delete_any";
}
