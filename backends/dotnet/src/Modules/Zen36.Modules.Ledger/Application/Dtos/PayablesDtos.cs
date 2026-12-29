using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record SupplierDto(
    Guid Id,
    string Code,
    string Name,
    string CurrencyCode,
    string PayableAccountCode,
    int PaymentTermsDays,
    string? TaxNumber,
    string? Email,
    bool IsActive);

public sealed record CreateSupplierRequest(
    string Code,
    string Name,
    string CurrencyCode,
    string PayableAccountCode,
    int PaymentTermsDays,
    string? TaxNumber,
    string? Email = null);

public sealed record UpdateSupplierRequest(string Name, int PaymentTermsDays, string? TaxNumber, string? Email = null);

public sealed record BillLineRequest(string Description, string ExpenseAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record CreateBillRequest(string SupplierCode, string SupplierInvoiceNumber, DateOnly BillDate, string? Reference, string Description, IReadOnlyList<BillLineRequest> Lines);

public sealed record BillLineDto(int LineNo, string Description, string ExpenseAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax);

public sealed record BillDto(
    Guid Id,
    string Number,
    string SupplierInvoiceNumber,
    string SupplierCode,
    DateOnly BillDate,
    DateOnly DueDate,
    string CurrencyCode,
    string? Reference,
    string Description,
    decimal NetTotal,
    decimal TaxTotal,
    decimal GrossTotal,
    decimal AmountPaid,
    decimal AmountCredited,
    decimal Outstanding,
    decimal? ExchangeRate,
    DateOnly? RateDate,
    Guid? JournalId,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ChangedBy,
    DateTimeOffset ChangedAt,
    string? SourceModule,
    IReadOnlyList<BillLineDto> Lines);

public sealed record PaymentAllocationRequest(Guid BillId, decimal Amount);

public sealed record CreatePaymentRequest(
    string SupplierCode,
    DateOnly PaymentDate,
    decimal Amount,
    string BankAccountCode,
    string? Reference,
    IReadOnlyList<PaymentAllocationRequest>? Allocations);

public sealed record PaymentAllocationDto(Guid BillId, decimal Amount);

public sealed record PaymentDto(
    Guid Id,
    string Number,
    string SupplierCode,
    DateOnly PaymentDate,
    string CurrencyCode,
    decimal Amount,
    decimal Unallocated,
    string BankAccountCode,
    string? Reference,
    decimal? ExchangeRate,
    DateOnly? RateDate,
    Guid? JournalId,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ChangedBy,
    DateTimeOffset ChangedAt,
    IReadOnlyList<PaymentAllocationDto> Allocations);

public sealed record ApAgingRowDto(
    string SupplierCode,
    string SupplierName,
    string CurrencyCode,
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal Total);
