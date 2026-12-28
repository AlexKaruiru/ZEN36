using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record BankAccountDto(Guid Id, string Code, string Name, string? BankName, string? AccountNumberLast4, string CurrencyCode, string GlAccountCode, bool IsActive);

public sealed record CreateBankAccountRequest(string Code, string Name, string? BankName, string? AccountNumberLast4, string GlAccountCode);

public sealed record UpdateBankAccountRequest(string Name, string? BankName, string? AccountNumberLast4);

public sealed record BankEntryDto(
    Guid Id,
    string Number,
    string BankAccountCode,
    BankEntryKind Kind,
    DateOnly EntryDate,
    decimal Amount,
    string CounterAccountCode,
    string? ToBankAccountCode,
    string Description,
    string? Reference,
    Guid? JournalId,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    string? ChangedBy,
    DateTimeOffset ChangedAt);

public sealed record CreateBankEntryRequest(
    string BankAccountCode,
    BankEntryKind Kind,
    DateOnly EntryDate,
    decimal Amount,
    string? CounterAccountCode,
    string? ToBankAccountCode,
    string Description,
    string? Reference);

public sealed record StatementLineRequest(DateOnly LineDate, string Description, string? Reference, decimal Amount);

public sealed record ImportStatementRequest(IReadOnlyList<StatementLineRequest> Lines);

public sealed record StatementLineDto(Guid Id, DateOnly LineDate, string Description, string? Reference, decimal Amount, Guid? MatchedJournalLineId);

public sealed record MatchRequest(Guid JournalLineId);

/// <param name="Matched">Matched to a statement line dated after the reconciliation day: still open on that day.</param>
public sealed record BookLineDto(Guid JournalLineId, long JournalNumber, DateOnly EntryDate, string Description, decimal Amount, bool Matched);

public sealed record AutoMatchDto(int Matched);

/// <summary>
/// Book balance should equal the statement balance plus book items not yet on the statement minus statement items not
/// yet in the books. Difference shows anything that doesn't explain (0 when reconciled).
/// </summary>
public sealed record ReconciliationDto(
    string BankAccountCode,
    DateOnly AsOf,
    decimal BookBalance,
    decimal StatementBalance,
    decimal UnmatchedBookTotal,
    decimal UnmatchedStatementTotal,
    decimal Difference,
    IReadOnlyList<BookLineDto> UnmatchedBookLines,
    IReadOnlyList<StatementLineDto> UnmatchedStatementLines);
