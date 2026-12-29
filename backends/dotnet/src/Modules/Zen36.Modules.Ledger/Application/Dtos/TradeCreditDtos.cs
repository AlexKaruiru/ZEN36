using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
// The same for receivables and payables: "party" is the customer or the supplier, "document" the invoice or the bill.
public sealed record TradeNoteLineRequest(string Description, string AccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record SaveTradeNoteRequest(
    string PartyCode, DateOnly Date, Guid? DocumentId, string? PartyNumber, string Description, IReadOnlyList<TradeNoteLineRequest> Lines);

public sealed record TradeNoteLineDto(int LineNo, string Description, string AccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax);

public sealed record TradeNoteDto(
    Guid Id,
    string Number,
    string PartyCode,
    DateOnly Date,
    Guid? DocumentId,
    string? DocumentNumber,
    string? PartyNumber,
    string? SourceModule,
    string? Reference,
    string CurrencyCode,
    string Description,
    decimal NetTotal,
    decimal TaxTotal,
    decimal GrossTotal,
    decimal Available,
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
    IReadOnlyList<TradeNoteLineDto> Lines);

public sealed record OpenCreditDto(CreditKind Kind, Guid Id, string Number, string PartyCode, DateOnly Date, string CurrencyCode, decimal Amount, decimal Available);

public sealed record CreditAllocationRequest(Guid DocumentId, decimal Amount);

public sealed record UseCreditRequest(CreditKind Kind, Guid SourceId, DateOnly Date, IReadOnlyList<CreditAllocationRequest> Allocations);

public sealed record CreditUseDto(
    Guid Id,
    string PartyCode,
    DateOnly Date,
    CreditKind SourceKind,
    Guid SourceId,
    string SourceNumber,
    Guid? DocumentId,
    Guid? RefundId,
    string TargetNumber,
    string CurrencyCode,
    decimal Amount,
    Guid? JournalId,
    string CreatedBy,
    DateTimeOffset CreatedAt);

public sealed record SaveRefundRequest(CreditKind Kind, Guid SourceId, DateOnly Date, decimal Amount, string BankAccountCode, string? Reference);

public sealed record RefundDto(
    Guid Id,
    string Number,
    string PartyCode,
    DateOnly Date,
    CreditKind SourceKind,
    Guid SourceId,
    string SourceNumber,
    string CurrencyCode,
    decimal Amount,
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
    DateTimeOffset ChangedAt);

internal static class TradeCreditMappings
{
    public static TradeNoteDto ToDto(this TradeNote n) => new(
        n.Id, n.Number, n.PartyCode, n.Date, n.DocumentId, n.DocumentNumber, n.PartyNumber, n.SourceModule, n.Reference, n.CurrencyCode, n.Description,
        n.NetTotal, n.TaxTotal, n.GrossTotal, n.Available, n.ExchangeRate, n.RateDate, n.JournalId,
        n.Status, n.VerifiedBy, n.VerifiedAt, n.VerifierRemarks, n.CreatedBy, n.CreatedAt, n.Maker, n.ChangedAt,
        [.. n.Lines.OrderBy(l => l.LineNo).Select(l => new TradeNoteLineDto(l.LineNo, l.Description, l.AccountCode, l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax))]);

    public static RefundDto ToDto(this TradeRefund r) => new(
        r.Id, r.Number, r.PartyCode, r.Date, r.SourceKind, r.SourceId, r.SourceNumber, r.CurrencyCode, r.Amount, r.BankAccountCode, r.Reference,
        r.ExchangeRate, r.RateDate, r.JournalId, r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt, r.Maker, r.ChangedAt);

    public static CreditUseDto ToDto(this CreditUse u) => new(
        u.Id, u.PartyCode, u.Date, u.SourceKind, u.SourceId, u.SourceNumber, u.DocumentId, u.TradeRefundId, u.TargetNumber, u.CurrencyCode, u.Amount, u.JournalId, u.CreatedBy, u.CreatedAt);

    public static OpenCreditDto ToOpenCredit(this ICreditSource s) => new(s.Kind, s.Id, s.Number, s.PartyCode, s.Date, s.CurrencyCode, s.Amount, s.Available);
}
