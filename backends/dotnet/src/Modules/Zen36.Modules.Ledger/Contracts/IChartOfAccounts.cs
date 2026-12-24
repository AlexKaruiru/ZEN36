namespace Zen36.Modules.Ledger.Contracts;

/// <summary>Read-only view of the chart of accounts, so other modules can check account codes in their setup.</summary>
public interface IChartOfAccounts
{
    /// <summary>The accounts found among <paramref name="codes"/>; missing codes are simply absent.</summary>
    Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);
}

/// <summary>The accounts to choose from in another module's forms: names only, for users who may not see the ledger itself.</summary>
public interface IAccountList
{
    Task<IReadOnlyList<LedgerAccountInfo>> ListActiveAsync(CancellationToken cancellationToken);
}

/// <param name="Type">Asset, Liability, Equity, Income or Expense.</param>
public sealed record LedgerAccountInfo(string Code, string Name, string Type, bool IsActive);
