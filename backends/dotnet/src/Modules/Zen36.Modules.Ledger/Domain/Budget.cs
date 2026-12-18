using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>Planned amounts for one account, one per month of the budget (index 0 = the first month).</summary>
public sealed record BudgetLineSpec(string AccountCode, IReadOnlyList<decimal> Amounts);

/// <summary>
/// A budget: monthly amounts per GL account over 1 to 24 months from a first-of-month start, in base currency.
/// Amounts are positive in the account's natural direction (expenses and assets as debits, income as credits).
/// Several budgets may cover the same months (e.g. "FY2027" and "FY2027-REV1"); reports name the one to use.
/// Maker-checker per the approval policy ("fin.budget"); any edit needs approval again.
/// </summary>
public sealed partial class Budget : ApprovableEntity
{
    public const string RecordType = "fin.budget";

    public const int CodeMaxLength = 20;

    public const int MaxMonths = 24;

    private readonly List<BudgetLine> _lines = [];

    private Budget() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DateOnly StartMonth { get; private set; }

    public int Months { get; private set; }

    public IReadOnlyList<BudgetLine> Lines => _lines;

    public DateOnly EndDate => StartMonth.AddMonths(Months).AddDays(-1);

    public static Result<Budget> Create(string code, string name, DateOnly startMonth, int months, IReadOnlyList<BudgetLineSpec> lines)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length > CodeMaxLength || !CodePattern().IsMatch(normalized))
        {
            return LedgerErrors.BudgetCodeInvalid;
        }

        if (startMonth.Day != 1 || months is < 1 or > MaxMonths)
        {
            return LedgerErrors.BudgetPeriodInvalid;
        }

        var budget = new Budget { Code = normalized, StartMonth = startMonth, Months = months };
        var set = budget.SetContent(name, lines);
        return set.IsFailure ? set.Error : budget;
    }

    /// <summary>Replaces name and lines; the budget needs approval again.</summary>
    public Result Update(string name, IReadOnlyList<BudgetLineSpec> lines)
    {
        var set = SetContent(name, lines);
        if (set.IsSuccess)
        {
            MarkEdited();
        }

        return set;
    }

    /// <summary>Budgeted amount for an account over the months that start inside [from, to].</summary>
    public decimal AmountFor(string accountCode, DateOnly from, DateOnly to)
    {
        var firstMonth = new DateOnly(from.Year, from.Month, 1);
        return _lines
            .Where(l => l.AccountCode == accountCode)
            .Where(l => StartMonth.AddMonths(l.MonthIndex) is var m && m >= firstMonth && m <= to)
            .Sum(l => l.Amount);
    }

    /// <summary>Spreads a total evenly over the months, rounded to <paramref name="decimals"/>; the last month takes the rounding rest.</summary>
    public static IReadOnlyList<decimal> Spread(decimal total, int months, int decimals)
    {
        var each = decimal.Round(total / months, decimals, MidpointRounding.ToZero);
        var amounts = Enumerable.Repeat(each, months).ToArray();
        amounts[^1] = total - (each * (months - 1));
        return amounts;
    }

    private Result SetContent(string name, IReadOnlyList<BudgetLineSpec> lines)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.BudgetNameRequired;
        }

        if (lines.Count == 0)
        {
            return LedgerErrors.BudgetNeedsLines;
        }

        var accounts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var account = (line.AccountCode ?? string.Empty).Trim();
            if (account.Length == 0 || !accounts.Add(account))
            {
                return LedgerErrors.BudgetLineInvalid(account);
            }

            if (line.Amounts.Count != Months || line.Amounts.Any(a => a < 0 || decimal.Round(a, 4) != a))
            {
                return LedgerErrors.BudgetAmountsInvalid(account, Months);
            }
        }

        Name = name.Trim();
        _lines.Clear();
        foreach (var line in lines)
        {
            for (var i = 0; i < Months; i++)
            {
                if (line.Amounts[i] != 0)
                {
                    _lines.Add(new BudgetLine(line.AccountCode.Trim(), i, line.Amounts[i]));
                }
            }
        }

        return Result.Success();
    }

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9._-]*$")]
    private static partial Regex CodePattern();
}

/// <summary>One account's amount for one month of a budget. Zero months are not stored.</summary>
public sealed class BudgetLine : Entity
{
    private BudgetLine() { } // EF Core

    internal BudgetLine(string accountCode, int monthIndex, decimal amount)
    {
        AccountCode = accountCode;
        MonthIndex = monthIndex;
        Amount = amount;
    }

    public Guid BudgetId { get; private set; }

    public string AccountCode { get; private set; } = string.Empty;

    public int MonthIndex { get; private set; }

    public decimal Amount { get; private set; }
}

/// <summary>Actual in the account's natural direction: debit-normal (Asset, Expense) = debit - credit, others = credit - debit.</summary>
public static class Actuals
{
    public static decimal Natural(AccountType type, decimal debit, decimal credit) =>
        type is AccountType.Asset or AccountType.Expense ? debit - credit : credit - debit;
}
