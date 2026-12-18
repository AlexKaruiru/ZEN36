using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// How other modules bill a customer (Sales invoices, Education fees, Healthcare billing). The invoice follows the
/// approval policy ("fin.ar_invoice") and posts to the ledger once approved. They never touch AR tables directly.
/// </summary>
public interface IReceivablesService
{
    Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken);
}

/// <param name="SourceModule">Licence code of the caller, e.g. "sales".</param>
public sealed record CreateArInvoiceCommand(
    string CustomerCode,
    DateOnly InvoiceDate,
    string? Reference,
    string Description,
    IReadOnlyList<ArInvoiceLineInput> Lines,
    string SourceModule);

/// <summary>Tax is added on top of quantity x price (exclusive) when TaxCode is given.</summary>
public sealed record ArInvoiceLineInput(string Description, string IncomeAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record ArInvoiceCreated(Guid InvoiceId, string Number, decimal GrossTotal, bool Posted);
