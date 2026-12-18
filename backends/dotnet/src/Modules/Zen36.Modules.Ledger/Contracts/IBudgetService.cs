using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>How other modules (Procurement requisitions, HR) check budget before committing spend.</summary>
public interface IBudgetService
{
    /// <summary>Approved budget minus actual postings for one account over the budget months that start in [from, to].</summary>
    Task<Result<BudgetAvailability>> AvailableAsync(string budgetCode, string accountCode, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

/// <summary>Amounts in base currency, in the account's natural direction. Available may be negative (over budget).</summary>
public sealed record BudgetAvailability(string BudgetCode, string AccountCode, DateOnly From, DateOnly To, decimal Budget, decimal Actual, decimal Available);
