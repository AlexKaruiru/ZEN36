namespace Zen36.SharedKernel.Auditing;

/// <summary>
/// Per-installation, per-module choice: does this kind of record need a second person to approve it (maker-checker)?
/// Some clients want approval in finance, others don't. Record types are "&lt;module licence code&gt;.&lt;record&gt;",
/// e.g. "fin.tax_code"; configured per module with optional per-record overrides.
/// </summary>
public interface IApprovalPolicy
{
    bool IsRequired(string recordType);
}

/// <summary>
/// Supervision per role per module: a role entry "supervised:&lt;module&gt;" (e.g. supervised:fin) makes every record its
/// holders create or edit in that module wait for a checker, even where the module's Approvals config says no approval.
/// It only ever adds a check, never removes one.
/// </summary>
public static class Supervision
{
    public const string Prefix = "supervised:";

    public static string For(string module) => Prefix + module;
}

public static class ApprovalPolicyExtensions
{
    public const string NotRequiredReason = "Auto-approved: approval not required by configuration.";

    /// <summary>
    /// Call after creating or editing an approvable record. When this installation does not require approval
    /// for <paramref name="recordType"/>, the record is approved at once by its maker (and says so in the remarks);
    /// otherwise it stays Pending for a checker.
    /// </summary>
    public static void ApplyApprovalPolicy(
        this ApprovableEntity record, IApprovalPolicy policy, string recordType, ICurrentUser maker, DateTimeOffset now)
    {
        var dot = recordType.IndexOf('.');
        var module = dot > 0 ? recordType[..dot] : recordType;
        if (record.Status == ApprovalStatus.Pending && !policy.IsRequired(recordType) && !maker.IsSupervisedIn(module))
        {
            record.AutoApprove(maker.UserName ?? "system", NotRequiredReason, now);
        }
    }
}
