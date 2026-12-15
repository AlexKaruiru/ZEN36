using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>An account in the chart of accounts. Audited (who created/changed it is stamped and logged).
/// Never deleted once created: deactivate it instead.</summary>
public sealed class Account : AuditableEntity
{
    private Account() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public AccountType Type { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<Account> Create(string code, string name, AccountType type)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return LedgerErrors.AccountCodeRequired;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.AccountNameRequired;
        }

        return new Account { Code = code.Trim(), Name = name.Trim(), Type = type, IsActive = true };
    }

    public void Deactivate() => IsActive = false;
}
