using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record JournalLineRequest(Guid AccountId, decimal Debit, decimal Credit, string? Memo);

public sealed record PostJournalRequest(DateOnly EntryDate, string? Reference, string Description, IReadOnlyList<JournalLineRequest> Lines);

public sealed record ReverseJournalRequest(DateOnly EntryDate, string? Description);

public sealed record JournalLineDto(Guid AccountId, string AccountCode, decimal Debit, decimal Credit, string? Memo);

public sealed record JournalEntryDto(
    Guid Id,
    long Number,
    DateOnly EntryDate,
    string? Reference,
    string Description,
    JournalStatus Status,
    Guid? ReversesJournalId,
    decimal TotalDebit,
    decimal TotalCredit,
    IReadOnlyList<JournalLineDto> Lines,
    Guid? ReversedByJournalId,
    string SourceModule,
    string PostedBy,
    DateTimeOffset PostedAt);

/// <summary>Which journals to list. <paramref name="Before"/>: only numbers below it (the next part of a long list).</summary>
public sealed record JournalFilter(DateOnly? From, DateOnly? To, Guid? AccountId, string? Search, long? Before, int Take);

public sealed record JournalSummaryDto(
    Guid Id,
    long Number,
    DateOnly EntryDate,
    string? Reference,
    string Description,
    JournalStatus Status,
    decimal Total,
    string SourceModule,
    string PostedBy,
    DateTimeOffset PostedAt);
