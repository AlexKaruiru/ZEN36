using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// The ONLY way other modules (Hr payroll, Procurement, Sales…) put money into the books.
/// They reference this namespace only, never Ledger's Domain, Application or Infrastructure.
/// </summary>
public interface IPostingService
{
    Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken);
}

/// <param name="SourceModule">Licence code of the caller, e.g. "hr".</param>
public sealed record PostJournalCommand(
    DateOnly EntryDate,
    string? Reference,
    string Description,
    IReadOnlyList<PostingLine> Lines,
    string SourceModule);

/// <summary>Other modules post by account code, not by Ledger's internal ids.</summary>
public sealed record PostingLine(string AccountCode, decimal Debit, decimal Credit, string? Memo = null);

public sealed record PostedJournal(Guid JournalId, long Number);
