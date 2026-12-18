using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>Debit and credit totals of one account over a date range.</summary>
public sealed record AccountBalance(string Code, string Name, AccountType Type, decimal Debit, decimal Credit)
{
    /// <summary>Debit minus credit.</summary>
    public decimal Net => Debit - Credit;

    /// <summary>Positive in the account's normal direction (see <see cref="Actuals.Natural"/>).</summary>
    public decimal Natural => Actuals.Natural(Type, Debit, Credit);
}

public sealed record StatementSection(IReadOnlyList<AccountBalance> Accounts, decimal Total);

public sealed record ProfitAndLoss(StatementSection Income, StatementSection Expenses, decimal NetProfit);

/// <summary>
/// CurrentEarnings = income - expense not yet closed to retained earnings (all dates up to AsOf).
/// Difference = assets - (liabilities + equity + current earnings); 0 unless the ledger is out of balance.
/// </summary>
public sealed record BalanceSheet(StatementSection Assets, StatementSection Liabilities, StatementSection Equity, decimal CurrentEarnings, decimal Difference);

/// <summary>Builds statements from account balances. Pure: the service loads the balances.</summary>
public static class FinancialStatements
{
    /// <summary>Source module stamped on year-end closing journals, so the P&amp;L can leave them out.</summary>
    public const string YearEndSource = "fin.year_end";

    public static ProfitAndLoss ProfitAndLoss(IEnumerable<AccountBalance> balances)
    {
        var list = balances.ToList();
        var income = Section(list, AccountType.Income);
        var expenses = Section(list, AccountType.Expense);
        return new ProfitAndLoss(income, expenses, income.Total - expenses.Total);
    }

    /// <param name="balances">All-time balances up to the report date.</param>
    public static BalanceSheet BalanceSheet(IEnumerable<AccountBalance> balances)
    {
        var list = balances.ToList();
        var assets = Section(list, AccountType.Asset);
        var liabilities = Section(list, AccountType.Liability);
        var equity = Section(list, AccountType.Equity);
        var earnings = ProfitAndLoss(list).NetProfit;
        return new BalanceSheet(assets, liabilities, equity, earnings, assets.Total - (liabilities.Total + equity.Total + earnings));
    }

    /// <summary>
    /// Closing lines for a year end: zero every Income and Expense balance and put the net into retained earnings.
    /// <paramref name="balances"/> are all-time up to the year end, so earlier closes are already netted out.
    /// </summary>
    public static Result<IReadOnlyList<(string Account, decimal Debit, decimal Credit)>> YearEndClosing(IEnumerable<AccountBalance> balances, string retainedEarningsAccount)
    {
        var lines = new List<(string Account, decimal Debit, decimal Credit)>();
        var total = 0m;
        foreach (var b in balances.Where(b => b.Type is AccountType.Income or AccountType.Expense && b.Net != 0).OrderBy(b => b.Code, StringComparer.Ordinal))
        {
            lines.Add(b.Net > 0 ? (b.Code, 0m, b.Net) : (b.Code, -b.Net, 0m));
            total += b.Net;
        }

        if (lines.Count == 0)
        {
            return LedgerErrors.YearEndNothingToClose;
        }

        if (total != 0)
        {
            // total > 0: expenses exceeded income (a loss), so retained earnings is debited.
            lines.Add(total > 0 ? (retainedEarningsAccount, total, 0m) : (retainedEarningsAccount, 0m, -total));
        }

        return lines;
    }

    private static StatementSection Section(List<AccountBalance> all, AccountType type)
    {
        var accounts = all.Where(b => b.Type == type && b.Net != 0).OrderBy(b => b.Code, StringComparer.Ordinal).ToList();
        return new StatementSection(accounts, accounts.Sum(b => b.Natural));
    }
}
