namespace Zen36.SharedKernel.Auditing;

public static class AuditErrors
{
    public static readonly Error NoUser = Error.Rule("audit.no_user", "A signed-in user is required.");
    public static readonly Error NotOwner = Error.Rule("audit.not_owner", "You can only delete records you created.");
    public static readonly Error ApprovedCannotDelete = Error.Conflict("audit.approved_cannot_delete", "An approved record cannot be deleted.");
    public static readonly Error MakerCannotCheck = Error.Rule("audit.maker_cannot_check", "The user who made the change cannot approve it.");

    public static readonly Error ChangedSinceSeen =
        Error.Conflict("audit.changed_since_seen", "The record was corrected after you opened it. Look at it again before you decide.");

    public static Error WrongStatus(ApprovalStatus status, string action) =>
        Error.Conflict("audit.wrong_status", $"Cannot {action} a record that is {status}.");
}
