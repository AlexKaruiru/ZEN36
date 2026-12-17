using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class PostingRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static readonly PostingRuleLineSpec[] SaleLines =
    [
        new(PostingSide.Debit, "1100", "gross", "Receivable"),
        new(PostingSide.Credit, "4000", "net", null),
        new(PostingSide.Credit, "2200", "tax", "  "),
    ];

    private sealed record User(string? UserName) : ICurrentUser
    {
        public bool HasPermission(string permission) => false;
    }

    /// <summary>Stamps the maker the way the save interceptor would.</summary>
    private static PostingRule Made(string maker = "maker", IReadOnlyList<PostingRuleLineSpec>? lines = null)
    {
        var rule = PostingRule.Create("sales.invoice", "Sales invoice", lines ?? SaleLines).Value;
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedBy))!.SetValue(rule, maker);
        return rule;
    }

    private static PostingRule Approved()
    {
        var rule = Made();
        Assert.True(rule.Approve(new User("checker"), null, Now).IsSuccess);
        return rule;
    }

    private static Dictionary<string, decimal> Amounts(decimal gross, decimal net, decimal tax) =>
        new() { ["gross"] = gross, ["net"] = net, ["tax"] = tax };

    [Fact]
    public void New_rule_is_pending_with_normalized_code_and_numbered_lines()
    {
        var rule = PostingRule.Create("  Sales.Invoice ", " Sales invoice ", SaleLines).Value;

        Assert.Equal("sales.invoice", rule.Code);
        Assert.Equal("Sales invoice", rule.Description);
        Assert.Equal(ApprovalStatus.Pending, rule.Status);
        Assert.Equal([1, 2, 3], rule.Lines.Select(l => l.LineNo));
        Assert.Null(rule.Lines[2].Memo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1sales")]
    [InlineData("sales..invoice")]
    [InlineData("sales invoice")]
    [InlineData("sales.")]
    public void Bad_codes_are_refused(string code) =>
        Assert.Equal(LedgerErrors.RuleCodeInvalid, PostingRule.Create(code, "d", SaleLines).Error);

    [Fact]
    public void Code_longer_than_50_is_refused() =>
        Assert.Equal(LedgerErrors.RuleCodeInvalid, PostingRule.Create(new string('a', 51), "d", SaleLines).Error);

    [Fact]
    public void Description_is_required() =>
        Assert.Equal(LedgerErrors.RuleDescriptionRequired, PostingRule.Create("x", " ", SaleLines).Error);

    [Fact]
    public void One_sided_or_single_line_rules_are_refused()
    {
        PostingRuleLineSpec[] debitsOnly = [new(PostingSide.Debit, "1", "a", null), new(PostingSide.Debit, "2", "b", null)];
        PostingRuleLineSpec[] single = [new(PostingSide.Debit, "1", "a", null)];

        Assert.Equal(LedgerErrors.RuleNeedsBothSides, PostingRule.Create("x", "d", debitsOnly).Error);
        Assert.Equal(LedgerErrors.RuleNeedsBothSides, PostingRule.Create("x", "d", single).Error);
    }

    [Theory]
    [InlineData("Gross", "1100")]
    [InlineData("9gross", "1100")]
    [InlineData("gross", " ")]
    public void Bad_line_reports_its_number(string key, string account)
    {
        PostingRuleLineSpec[] lines = [new(PostingSide.Credit, "4000", "net", null), new(PostingSide.Debit, account, key, null)];

        Assert.Equal(LedgerErrors.RuleLineInvalid(2), PostingRule.Create("x", "d", lines).Error);
    }

    [Fact]
    public void Pending_rule_cannot_post() =>
        Assert.Equal("ledger.rule_not_approved", Made().Apply(Amounts(116, 100, 16)).Error.Code);

    [Fact]
    public void Approved_rule_maps_amounts_to_sides_in_line_order()
    {
        var lines = Approved().Apply(Amounts(116, 100, 16)).Value;

        Assert.Equal(
            [new RuleOutputLine("1100", 116, 0, "Receivable"), new RuleOutputLine("4000", 0, 100, null), new RuleOutputLine("2200", 0, 16, null)],
            lines);
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
    }

    [Fact]
    public void Zero_amount_skips_its_line()
    {
        var lines = Approved().Apply(Amounts(100, 100, 0)).Value;

        Assert.DoesNotContain(lines, l => l.AccountCode == "2200");
        Assert.Equal(2, lines.Count);
    }

    [Fact]
    public void Unknown_missing_and_negative_amounts_are_refused()
    {
        var rule = Approved();
        var unknown = Amounts(116, 100, 16);
        unknown["discount"] = 1;

        Assert.Equal("ledger.rule_amount_unknown", rule.Apply(unknown).Error.Code);
        Assert.Equal("ledger.rule_amount_missing", rule.Apply(new Dictionary<string, decimal> { ["gross"] = 1, ["net"] = 1 }).Error.Code);
        Assert.Equal(LedgerErrors.RuleAmountNegative("tax"), rule.Apply(Amounts(84, 100, -16)).Error);
    }

    [Fact]
    public void Maker_cannot_approve_own_rule()
    {
        var rule = Made("alice");

        Assert.Equal(AuditErrors.MakerCannotCheck, rule.Approve(new User("ALICE"), null, Now).Error);
        Assert.Equal(ApprovalStatus.Pending, rule.Status);
    }

    [Fact]
    public void Update_replaces_lines_and_needs_approval_again()
    {
        var rule = Approved();
        PostingRuleLineSpec[] lines = [new(PostingSide.Debit, "1000", "amount", null), new(PostingSide.Credit, "4000", "amount", null)];

        Assert.True(rule.Update("Cash sale", lines).IsSuccess);
        Assert.Equal(ApprovalStatus.Pending, rule.Status);
        Assert.Null(rule.VerifiedBy);
        Assert.Equal(["1000", "4000"], rule.Lines.Select(l => l.AccountCode));
        Assert.Equal("ledger.rule_not_approved", rule.Apply(new Dictionary<string, decimal> { ["amount"] = 5 }).Error.Code);
    }

    [Fact]
    public void Failed_update_keeps_rule_unchanged_and_approved()
    {
        var rule = Approved();

        Assert.True(rule.Update(" ", SaleLines).IsFailure);
        Assert.Equal(ApprovalStatus.Approved, rule.Status);
        Assert.Equal("Sales invoice", rule.Description);
        Assert.Equal(3, rule.Lines.Count);
    }
}
