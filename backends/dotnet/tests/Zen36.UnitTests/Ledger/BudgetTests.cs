using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class BudgetTests
{
    private static readonly DateOnly Jan = new(2027, 1, 1);

    private static Budget Make(params BudgetLineSpec[] lines) => Budget.Create("fy2027", "Plan 2027", Jan, 3, lines).Value;

    [Fact]
    public void Spread_puts_the_rounding_rest_in_the_last_month()
    {
        Assert.Equal([33.33m, 33.33m, 33.34m], Budget.Spread(100m, 3, 2));
        Assert.Equal([8m, 8m, 9m], Budget.Spread(25m, 3, 0));
        Assert.Equal(1000m, Budget.Spread(1000m, 12, 2).Sum());
    }

    [Fact]
    public void Amount_for_sums_the_months_that_start_in_the_range()
    {
        var budget = Make(new BudgetLineSpec("6100", [100m, 200m, 300m]), new BudgetLineSpec("6200", [5m, 0m, 0m]));

        Assert.Equal("FY2027", budget.Code);
        Assert.Equal(new DateOnly(2027, 3, 31), budget.EndDate);
        Assert.Equal(600m, budget.AmountFor("6100", Jan, budget.EndDate));
        Assert.Equal(500m, budget.AmountFor("6100", new DateOnly(2027, 2, 15), new DateOnly(2027, 3, 31))); // Feb counts from its 1st
        Assert.Equal(100m, budget.AmountFor("6100", Jan, new DateOnly(2027, 1, 31)));
        Assert.Equal(0m, budget.AmountFor("9999", Jan, budget.EndDate));
        Assert.Single(budget.Lines, l => l.AccountCode == "6200"); // zero months are not stored
    }

    [Fact]
    public void Create_rules()
    {
        BudgetLineSpec ok = new("6100", [1m, 1m, 1m]);

        Assert.Equal(LedgerErrors.BudgetPeriodInvalid, Budget.Create("B", "x", new DateOnly(2027, 1, 2), 3, [ok]).Error);
        Assert.Equal(LedgerErrors.BudgetPeriodInvalid, Budget.Create("B", "x", Jan, 25, [ok]).Error);
        Assert.Equal(LedgerErrors.BudgetCodeInvalid, Budget.Create("bad code", "x", Jan, 3, [ok]).Error);
        Assert.Equal(LedgerErrors.BudgetNeedsLines, Budget.Create("B", "x", Jan, 3, []).Error);
        Assert.Equal("ledger.budget_line_invalid", Budget.Create("B", "x", Jan, 3, [ok, ok]).Error.Code);
        Assert.Equal("ledger.budget_amounts_invalid", Budget.Create("B", "x", Jan, 3, [new("6100", [1m, 1m])]).Error.Code);
        Assert.Equal("ledger.budget_amounts_invalid", Budget.Create("B", "x", Jan, 3, [new("6100", [1m, -1m, 1m])]).Error.Code);
    }

    [Fact]
    public void Editing_an_approved_budget_sends_it_back_for_approval()
    {
        var budget = Make(new BudgetLineSpec("6100", [1m, 1m, 1m]));
        budget.AutoApprove("dev.user", "test", DateTimeOffset.UtcNow);
        Assert.Equal(ApprovalStatus.Approved, budget.Status);

        Assert.True(budget.Update("Plan 2027 rev", [new BudgetLineSpec("6100", [2m, 2m, 2m])]).IsSuccess);

        Assert.Equal(ApprovalStatus.Pending, budget.Status);
        Assert.Equal(6m, budget.AmountFor("6100", Jan, budget.EndDate));
    }

    [Theory]
    [InlineData(AccountType.Expense, 100, 30, 70)]
    [InlineData(AccountType.Asset, 100, 30, 70)]
    [InlineData(AccountType.Income, 30, 100, 70)]
    [InlineData(AccountType.Liability, 30, 100, 70)]
    public void Actuals_follow_the_accounts_natural_side(AccountType type, int debit, int credit, int expected) =>
        Assert.Equal(expected, Actuals.Natural(type, debit, credit));
}
