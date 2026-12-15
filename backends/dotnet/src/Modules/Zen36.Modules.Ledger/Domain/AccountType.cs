namespace Zen36.Modules.Ledger.Domain;

/// <summary>Asset and Expense accounts grow with debits; Liability, Equity and Income grow with credits.</summary>
public enum AccountType
{
    Asset,
    Liability,
    Equity,
    Income,
    Expense,
}
