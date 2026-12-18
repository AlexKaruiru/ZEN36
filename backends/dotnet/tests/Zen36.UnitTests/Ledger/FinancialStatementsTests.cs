using Zen36.Modules.Ledger.Domain;

namespace Zen36.UnitTests.Ledger;

public sealed class FinancialStatementsTests
{
    // A balanced ledger: capital 1000, sales 500 (cash), rent 200 (cash), loan 300 (cash).
    private static readonly AccountBalance[] Ledger =
    [
        new("1010", "Bank", AccountType.Asset, 1800m, 200m),
        new("2100", "Loan", AccountType.Liability, 0m, 300m),
        new("3000", "Capital", AccountType.Equity, 0m, 1000m),
        new("4000", "Sales", AccountType.Income, 0m, 500m),
        new("6100", "Rent", AccountType.Expense, 200m, 0m),
    ];

    [Fact]
    public void Profit_and_loss_nets_income_and_expenses()
    {
        var pl = FinancialStatements.ProfitAndLoss(Ledger);

        Assert.Equal(500m, pl.Income.Total);
        Assert.Equal(200m, pl.Expenses.Total);
        Assert.Equal(300m, pl.NetProfit);
    }

    [Fact]
    public void Balance_sheet_balances_with_current_earnings()
    {
        var bs = FinancialStatements.BalanceSheet(Ledger);

        Assert.Equal(1600m, bs.Assets.Total);
        Assert.Equal(300m, bs.Liabilities.Total);
        Assert.Equal(1000m, bs.Equity.Total);
        Assert.Equal(300m, bs.CurrentEarnings);
        Assert.Equal(0m, bs.Difference);
    }

    [Fact]
    public void Year_end_closing_zeroes_pl_into_retained_earnings()
    {
        var lines = FinancialStatements.YearEndClosing(Ledger, "3100").Value;

        Assert.Equal([("4000", 500m, 0m), ("6100", 0m, 200m), ("3100", 0m, 300m)], lines);
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
    }

    [Fact]
    public void After_closing_the_balance_sheet_still_balances_and_nothing_is_left_to_close()
    {
        var closed = Ledger.Select(b => b.Type is AccountType.Income or AccountType.Expense ? b with { Debit = 500m, Credit = 500m } : b)
            .Append(new AccountBalance("3100", "Retained earnings", AccountType.Equity, 0m, 300m))
            .ToList();
        closed[^2] = closed[^2] with { Debit = 200m, Credit = 200m };

        var bs = FinancialStatements.BalanceSheet(closed);

        Assert.Equal(0m, bs.CurrentEarnings);
        Assert.Equal(1300m, bs.Equity.Total);
        Assert.Equal(0m, bs.Difference);
        Assert.Equal(LedgerErrors.YearEndNothingToClose, FinancialStatements.YearEndClosing(closed, "3100").Error);
    }

    [Fact]
    public void A_loss_debits_retained_earnings()
    {
        AccountBalance[] loss = [new("4000", "Sales", AccountType.Income, 0m, 100m), new("6100", "Rent", AccountType.Expense, 250m, 0m)];

        var lines = FinancialStatements.YearEndClosing(loss, "3100").Value;

        Assert.Contains(("3100", 150m, 0m), lines);
        Assert.Equal(-150m, FinancialStatements.ProfitAndLoss(loss).NetProfit);
    }
}
