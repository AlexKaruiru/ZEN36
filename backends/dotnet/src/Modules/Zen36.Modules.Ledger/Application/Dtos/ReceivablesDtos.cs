using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record CustomerDto(
    Guid Id,
    string Code,
    string Name,
    string CurrencyCode,
    string ReceivableAccountCode,
    int PaymentTermsDays,
    decimal? CreditLimit,
    string? TaxNumber,
    string? Email,
    bool IsActive);

public sealed record CreateCustomerRequest(
    string Code,
    string Name,
    string CurrencyCode,
    string ReceivableAccountCode,
    int PaymentTermsDays,
    decimal? CreditLimit,
    string? TaxNumber,
    string? Email = null);

public sealed record UpdateCustomerRequest(string Name, int PaymentTermsDays, decimal? CreditLimit, string? TaxNumber, string? Email = null);

public sealed record InvoiceLineRequest(string Description, string IncomeAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record CreateInvoiceRequest(string CustomerCode, DateOnly InvoiceDate, string? Reference, string Description, IReadOnlyList<InvoiceLineRequest> Lines);

public sealed record InvoiceLineDto(int LineNo, string Description, string IncomeAccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax);

public sealed record InvoiceDto(
    Guid Id,
    string Number,
    string CustomerCode,
    DateOnly InvoiceDate,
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
    IReadOnlyList<InvoiceLineDto> Lines);

public sealed record AllocationRequest(Guid InvoiceId, decimal Amount);

public sealed record CreateReceiptRequest(
    string CustomerCode,
    DateOnly ReceiptDate,
    decimal Amount,
    string BankAccountCode,
    string? Reference,
    IReadOnlyList<AllocationRequest>? Allocations);

public sealed record AllocationDto(Guid InvoiceId, decimal Amount);

public sealed record ReceiptDto(
    Guid Id,
    string Number,
    string CustomerCode,
    DateOnly ReceiptDate,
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
    IReadOnlyList<AllocationDto> Allocations);

public sealed record AgingRowDto(
    string CustomerCode,
    string CustomerName,
    string CurrencyCode,
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal Total);
