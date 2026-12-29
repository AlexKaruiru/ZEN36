using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>Lets a pack keep one AR customer per person it bills (a student, a patient) without touching AR tables.</summary>
public interface ICustomerDirectory
{
    /// <summary>Creates the customer when the code is new; an existing customer is left as it is. Safe to repeat.</summary>
    Task<Result> EnsureCustomerAsync(EnsureCustomerCommand command, CancellationToken cancellationToken);
}

/// <summary>The customers to choose from in another module's forms: names only, for users who may not see receivables.</summary>
public interface ICustomerList
{
    Task<IReadOnlyList<CustomerName>> ListNamesAsync(CancellationToken cancellationToken);
}

public sealed record CustomerName(string Code, string Name, bool IsActive, string CurrencyCode = "");

public sealed record EnsureCustomerCommand(string Code, string Name, string CurrencyCode, string ReceivableAccountCode);
