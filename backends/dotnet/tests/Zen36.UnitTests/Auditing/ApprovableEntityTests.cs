using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Auditing;

public sealed class ApprovableEntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    private sealed class Policy : ApprovableEntity
    {
        public Policy(string maker)
        {
            // In the app the save interceptor stamps CreatedBy; tests set it through the same private setter.
            typeof(AuditableEntity).GetProperty(nameof(CreatedBy))!.SetValue(this, maker);
        }

        public void Rename() => MarkEdited();
    }

    private sealed class User(string? name, params string[] permissions) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => permissions.Contains(permission);
    }

    [Fact]
    public void Checker_approves_pending_record()
    {
        var policy = new Policy("maker");

        var result = policy.Approve(new User("checker"), "ok", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApprovalStatus.Approved, policy.Status);
        Assert.Equal("checker", policy.VerifiedBy);
    }

    [Fact]
    public void Maker_cannot_approve_own_change() =>
        Assert.Equal("audit.maker_cannot_check", new Policy("maker").Approve(new User("MAKER"), null, Now).Error.Code);

    [Fact]
    public void Edit_after_approval_needs_approval_again()
    {
        var policy = new Policy("maker");
        policy.Approve(new User("checker"), null, Now);

        policy.Rename();

        Assert.Equal(ApprovalStatus.Pending, policy.Status);
        Assert.Null(policy.VerifiedBy);
    }

    [Fact]
    public void Only_creator_can_delete_unless_bypass()
    {
        var policy = new Policy("maker");

        Assert.Equal("audit.not_owner", policy.EnsureCanDelete(new User("someone")).Error.Code);
        Assert.True(policy.EnsureCanDelete(new User("maker")).IsSuccess);
        Assert.True(policy.EnsureCanDelete(new User("boss", AuditPermissions.BypassOwnerDelete)).IsSuccess);
    }

    [Fact]
    public void Approved_record_cannot_be_deleted_by_creator()
    {
        var policy = new Policy("maker");
        policy.Approve(new User("checker"), null, Now);

        Assert.Equal("audit.approved_cannot_delete", policy.EnsureCanDelete(new User("maker")).Error.Code);
    }

    [Fact]
    public void Remarks_are_capped_not_truncation_errors()
    {
        var policy = new Policy("maker");
        policy.AutoApprove("system", new string('x', 900), Now);

        Assert.Equal(ApprovableEntity.RemarksMaxLength, policy.VerifierRemarks!.Length);
    }
}
