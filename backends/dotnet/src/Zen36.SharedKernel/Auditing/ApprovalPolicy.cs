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
        if (record.Status == ApprovalStatus.Pending && !policy.IsRequired(recordType))
        {
            record.AutoApprove(maker.UserName ?? "system", NotRequiredReason, now);
        }
    }
}
