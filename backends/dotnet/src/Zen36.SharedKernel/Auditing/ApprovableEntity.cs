namespace Zen36.SharedKernel.Auditing;

public enum ApprovalStatus
{
    Draft,
    Pending,
    Approved,
    Rejected,
    Returned,
}

/// <summary>
/// Rung 4: audit stamps + soft delete + maker-checker. A change by the maker leaves the record Pending
/// until a different user (the checker) approves, rejects or returns it. Entities that don't need a
/// checker call <see cref="AutoApprove"/> instead.
/// </summary>
public abstract class ApprovableEntity : SoftDeletableEntity
{
    public const int RemarksMaxLength = 500;

    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;

    /// <summary>
    /// Who entered what waits for approval: stamped by the save interceptor when the record is added or edited
    /// (<see cref="MarkEdited"/>), not by other changes such as disabling a user or deciding. Kept once decided. Null only on
    /// records decided before the column existed.
    /// </summary>
    public string? Maker { get; private set; }

    public string? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? VerifierRemarks { get; private set; }

    private bool _edited;

    /// <summary>
    /// True once after <see cref="MarkEdited"/>. The save interceptor uses it to stamp the editor as the maker even when
    /// only child rows changed, so nobody approves their own edit of someone else's pending record.
    /// </summary>
    public bool TakeEdited()
    {
        var edited = _edited;
        _edited = false;
        return edited;
    }

    /// <summary>Call from every domain method that edits the record: an edit needs approval again.</summary>
    protected void MarkEdited()
    {
        _edited = true;
        Status = ApprovalStatus.Pending;
        VerifiedBy = null;
        VerifiedAt = null;
        VerifierRemarks = null;
    }

    /// <summary>Keep as a draft (not yet sent for approval). New records start Pending unless this is called.</summary>
    protected void StartAsDraft() => Status = ApprovalStatus.Draft;

    public Result Submit()
    {
        if (Status is not (ApprovalStatus.Draft or ApprovalStatus.Returned))
        {
            return AuditErrors.WrongStatus(Status, "submit");
        }

        Status = ApprovalStatus.Pending;
        return Result.Success();
    }

    public Result Approve(ICurrentUser checker, string? remarks, DateTimeOffset now) => Decide(ApprovalStatus.Approved, checker, remarks, now);

    public Result Reject(ICurrentUser checker, string? remarks, DateTimeOffset now) => Decide(ApprovalStatus.Rejected, checker, remarks, now);

    /// <summary>Send back to the maker for changes.</summary>
    public Result Return(ICurrentUser checker, string? remarks, DateTimeOffset now) => Decide(ApprovalStatus.Returned, checker, remarks, now);

    /// <summary>For entities that skip maker-checker. The reason is kept in the remarks so the record explains itself.</summary>
    public void AutoApprove(string userName, string reason, DateTimeOffset now)
    {
        Status = ApprovalStatus.Approved;
        VerifiedBy = userName;
        VerifiedAt = now;
        VerifierRemarks = Cap(reason);
    }

    /// <summary>Owner rule from <see cref="SoftDeletableEntity"/>, plus: an approved record can't be deleted.</summary>
    public override Result EnsureCanDelete(ICurrentUser user, string bypassPermission = AuditPermissions.BypassOwnerDelete)
    {
        if (user.HasPermission(bypassPermission))
        {
            return Result.Success();
        }

        var owner = base.EnsureCanDelete(user, bypassPermission);
        if (owner.IsFailure)
        {
            return owner;
        }

        return Status == ApprovalStatus.Approved && BlockDeleteWhenApproved ? AuditErrors.ApprovedCannotDelete : Result.Success();
    }

    /// <summary>Auto-approved entities override this with false, or their creator could never delete them.</summary>
    protected virtual bool BlockDeleteWhenApproved => true;

    private Result Decide(ApprovalStatus outcome, ICurrentUser checker, string? remarks, DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Pending)
        {
            return AuditErrors.WrongStatus(Status, outcome.ToString().ToLowerInvariant());
        }

        if (string.IsNullOrWhiteSpace(checker.UserName))
        {
            return AuditErrors.NoUser;
        }

        // Both: whoever entered the change, also when someone else touched the record since, and that someone else.
        if (string.Equals(checker.UserName, Maker, StringComparison.OrdinalIgnoreCase)
            || string.Equals(checker.UserName, LastChangedBy, StringComparison.OrdinalIgnoreCase))
        {
            return AuditErrors.MakerCannotCheck;
        }

        Status = outcome;
        VerifiedBy = checker.UserName;
        VerifiedAt = now;
        VerifierRemarks = Cap(remarks);
        return Result.Success();
    }

    private static string? Cap(string? remarks) =>
        remarks is { Length: > RemarksMaxLength } ? remarks[..RemarksMaxLength] : remarks;
}
