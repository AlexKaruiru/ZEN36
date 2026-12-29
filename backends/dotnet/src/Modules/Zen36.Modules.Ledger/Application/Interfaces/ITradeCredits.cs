using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Interfaces;

/// <summary>A customer or a supplier, as far as a note needs it.</summary>
/// <param name="ControlAccountCode">Its receivable or payable account.</param>
public sealed record TradeParty(Guid Id, string Code, string CurrencyCode, string ControlAccountCode);

/// <summary>Credit notes, debit notes, leftover credit and refunds, for both sides.</summary>
public interface ITradeCreditRepository
{
    Task<TradeParty?> GetPartyAsync(TradeSide side, string code, CancellationToken cancellationToken);

    /// <summary>Without a lock and not tracked: for an early, clear error.</summary>
    Task<IOpenDocument?> GetDocumentAsync(TradeSide side, Guid id, CancellationToken cancellationToken);

    /// <summary>Tracked and row-locked, so nothing else settles or credits them meanwhile. Call inside InTransactionAsync, after locking the source.</summary>
    Task<IReadOnlyList<IOpenDocument>> LockDocumentsAsync(TradeSide side, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<ICreditSource?> GetSourceAsync(TradeSide side, CreditKind kind, Guid id, CancellationToken cancellationToken);

    /// <summary>Tracked and row-locked. Call inside InTransactionAsync.</summary>
    Task<ICreditSource?> LockSourceAsync(TradeSide side, CreditKind kind, Guid id, CancellationToken cancellationToken);

    /// <summary>Everything with something left, oldest first.</summary>
    Task<IReadOnlyList<ICreditSource>> ListOpenAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradeNote>> ListNotesAsync(TradeSide side, string? partyCode, Guid? documentId, CancellationToken cancellationToken);

    Task<TradeNote?> GetNoteAsync(TradeSide side, Guid id, bool track, CancellationToken cancellationToken);

    Task<TradeNote?> FindNoteAsync(string sourceModule, string reference, CancellationToken cancellationToken);

    Task<IReadOnlyList<TradeRefund>> ListRefundsAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken);

    Task<TradeRefund?> GetRefundAsync(TradeSide side, Guid id, bool track, CancellationToken cancellationToken);

    /// <param name="recordId">Of a receipt, payment, note, invoice, bill or refund: what it was used for, or paid with.</param>
    Task<IReadOnlyList<CreditUse>> ListUsesAsync(TradeSide side, string? partyCode, Guid? recordId, CancellationToken cancellationToken);

    void Add(AuditableEntity record);
}

public interface ITradeNoteService
{
    Task<IReadOnlyList<TradeNoteDto>> ListAsync(TradeSide side, string? partyCode, Guid? documentId, CancellationToken cancellationToken);

    Task<Result<TradeNoteDto>> GetAsync(TradeSide side, Guid id, CancellationToken cancellationToken);

    /// <summary>A new one, or with <paramref name="correctId"/> one that still waits for approval, corrected.</summary>
    Task<Result<TradeNoteDto>> SaveAsync(TradeSide side, Guid? correctId, SaveTradeNoteRequest request, CancellationToken cancellationToken);

    Task<Result<TradeNoteDto>> DecideAsync(TradeSide side, Guid id, bool approve, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}

public interface ITradeCreditService
{
    Task<IReadOnlyList<OpenCreditDto>> ListOpenAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<CreditUseDto>> ListUsesAsync(TradeSide side, string? partyCode, Guid? recordId, CancellationToken cancellationToken);

    /// <summary>Settles invoices or bills with credit left over. At once: no money moves.</summary>
    Task<Result<OpenCreditDto>> UseAsync(TradeSide side, UseCreditRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<RefundDto>> ListRefundsAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken);

    Task<Result<RefundDto>> GetRefundAsync(TradeSide side, Guid id, CancellationToken cancellationToken);

    /// <inheritdoc cref="ITradeNoteService.SaveAsync"/>
    Task<Result<RefundDto>> SaveRefundAsync(TradeSide side, Guid? correctId, SaveRefundRequest request, CancellationToken cancellationToken);

    Task<Result<RefundDto>> DecideRefundAsync(TradeSide side, Guid id, bool approve, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}
