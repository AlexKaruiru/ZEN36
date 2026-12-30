using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// How other modules bill a customer (Sales invoices, Education fees, Healthcare billing). The invoice follows the
/// approval policy ("fin.ar_invoice") and posts to the ledger once approved. They never touch AR tables directly.
/// </summary>
public interface IReceivablesService
{
    Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken);

    /// <summary>Null when the customer code does not exist.</summary>
    Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken);

    /// <summary>What the customer may owe and owes now, in the customer's currency. Null when the code does not exist.</summary>
    Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken);

    /// <summary>
    /// The customer's invoice with this reference, if any (pending, rejected or posted). Lets a caller whose own save
    /// failed after <see cref="CreateInvoiceAsync"/> find the invoice again instead of creating a second one.
    /// </summary>
    Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken);
}

public sealed record CustomerInfo(string Code, string Name, string CurrencyCode, bool IsBaseCurrency, bool IsActive);

/// <param name="Limit">Null: no limit.</param>
/// <param name="Owes">Unpaid invoices, those waiting for approval included.</param>
/// <param name="Overdue">Of what is owed, past its due date today.</param>
/// <param name="OldestDueDate">Of the invoices that are overdue; null: none.</param>
public sealed record CustomerCredit(decimal? Limit, decimal Owes, decimal Overdue, DateOnly? OldestDueDate);

/// <param name="Rejected">Refused at approval, for good: the caller may free what it billed and bill it again under a new reference.</param>
public sealed record ExistingArInvoice(Guid InvoiceId, string Number, decimal GrossTotal, bool Posted, bool Rejected = false);

/// <param name="SourceModule">Licence code of the caller, e.g. "sales".</param>
/// <param name="CreditChecked">The caller checked the credit limit before it delivered, so the invoice is not refused for it.</param>
public sealed record CreateArInvoiceCommand(
    string CustomerCode,
    DateOnly InvoiceDate,
    string? Reference,
    string Description,
    IReadOnlyList<ArInvoiceLineInput> Lines,
    string SourceModule,
    bool CreditChecked = false);

/// <summary>Tax is added on top of quantity x price (exclusive) when TaxCode is given.</summary>
public sealed record ArInvoiceLineInput(string Description, string IncomeAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record ArInvoiceCreated(Guid InvoiceId, string Number, decimal GrossTotal, bool Posted);
