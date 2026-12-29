using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// How other modules book what we owe a supplier (Procurement: a goods-received invoice, HR: a payroll vendor). The bill follows the
/// approval policy ("fin.ap_bill") and posts to the ledger once approved. They never touch AP tables directly.
/// </summary>
public interface IPayablesService
{
    Task<Result<ApBillCreated>> CreateBillAsync(CreateApBillCommand command, CancellationToken cancellationToken);

    /// <summary>Null when the supplier does not exist.</summary>
    Task<SupplierInfo?> GetSupplierAsync(string supplierCode, CancellationToken cancellationToken);

    /// <summary>
    /// The bill already booked for this supplier invoice number (any status), or null. Lets a caller whose own save was
    /// lost after <see cref="CreateBillAsync"/> find its bill again (compare <see cref="ExistingApBill.Reference"/>).
    /// </summary>
    Task<ExistingApBill?> FindBillAsync(string supplierCode, string supplierInvoiceNumber, CancellationToken cancellationToken);
}

/// <summary>The suppliers to choose from in another module's forms: names only, for users who may not see payables.</summary>
public interface ISupplierList
{
    Task<IReadOnlyList<SupplierName>> ListActiveAsync(CancellationToken cancellationToken);

    /// <summary>Those no longer in use included: old documents still name them.</summary>
    Task<IReadOnlyList<SupplierName>> ListNamesAsync(CancellationToken cancellationToken);
}

public sealed record SupplierName(string Code, string Name, bool IsActive = true, string CurrencyCode = "");

public sealed record SupplierInfo(string Code, string Name, string CurrencyCode, bool IsBaseCurrency, bool IsActive);

public sealed record ExistingApBill(Guid InvoiceId, string Number, string? Reference, decimal GrossTotal, bool Posted);

/// <param name="SourceModule">Licence code of the caller, e.g. "proc".</param>
public sealed record CreateApBillCommand(
    string SupplierCode,
    string SupplierInvoiceNumber,
    DateOnly BillDate,
    string? Reference,
    string Description,
    IReadOnlyList<ApBillLineInput> Lines,
    string SourceModule);

/// <summary>Input tax is added on top of quantity x price (exclusive) when TaxCode is given.</summary>
public sealed record ApBillLineInput(string Description, string ExpenseAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record ApBillCreated(Guid InvoiceId, string Number, decimal GrossTotal, bool Posted);
