using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Auditing;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Auditing;

public sealed class ApprovalPolicyTests
{
    private sealed class Monitor(ApprovalOptions value) : IOptionsMonitor<ApprovalOptions>
    {
        public ApprovalOptions CurrentValue => value;

        public ApprovalOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<ApprovalOptions, string?> listener) => null;
    }

    private sealed record User(string? UserName) : ICurrentUser
    {
        public bool HasPermission(string permission) => false;
    }

    private static ConfigApprovalPolicy Policy(bool byDefault, params (string Module, bool? Required, (string Record, bool Required)[] Records)[] modules) =>
        new(new Monitor(new ApprovalOptions
        {
            RequiredByDefault = byDefault,
            Modules = modules.ToDictionary(
                m => m.Module,
                m => new ModuleApprovalOptions { Required = m.Required, Records = m.Records.ToDictionary(r => r.Record, r => r.Required) }),
        }));

    [Fact]
    public void Unlisted_module_uses_the_default() =>
        Assert.True(Policy(true).IsRequired("fin.tax_code"));

    [Fact]
    public void Module_setting_applies_to_all_its_records()
    {
        var policy = Policy(true, ("inv", false, []));

        Assert.False(policy.IsRequired("inv.item"));
        Assert.True(policy.IsRequired("fin.tax_code"));
    }

    [Fact]
    public void Record_override_beats_module_setting_case_insensitively()
    {
        var policy = Policy(false, ("FIN", true, [("Tax_Code", false)]));

        Assert.False(policy.IsRequired("fin.tax_code"));
        Assert.True(policy.IsRequired("fin.posting_rule"));
    }

    [Fact]
    public void Module_without_its_own_setting_falls_back_to_default() =>
        Assert.False(Policy(false, ("fin", null, [("posting_rule", true)])).IsRequired("fin.tax_code"));

    [Fact]
    public void Not_required_auto_approves_by_maker_required_stays_pending()
    {
        var now = DateTimeOffset.UnixEpoch;
        var free = TaxCode.Create("EXEMPT", "Exempt", 0, null, null).Value;
        var strict = TaxCode.Create("ZERO", "Zero", 0, null, null).Value;

        free.ApplyApprovalPolicy(Policy(true, ("fin", false, [])), TaxCode.RecordType, new User("alice"), now);
        strict.ApplyApprovalPolicy(Policy(true), TaxCode.RecordType, new User("alice"), now);

        Assert.Equal(ApprovalStatus.Approved, free.Status);
        Assert.Equal("alice", free.VerifiedBy);
        Assert.Equal(ApprovalPolicyExtensions.NotRequiredReason, free.VerifierRemarks);
        Assert.Equal(ApprovalStatus.Pending, strict.Status);
    }
}
