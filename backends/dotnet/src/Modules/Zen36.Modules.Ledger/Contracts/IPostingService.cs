using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// The ONLY way other modules (Hr payroll, Procurement, Sales…) put money into the books.
/// They reference this namespace only, never Ledger's Domain, Application or Infrastructure.
/// </summary>
public interface IPostingService
{
    Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken);

    /// <summary>Preferred: post a business event through an approved posting rule; the module never picks accounts.</summary>
    Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken);
}

/// <param name="RuleCode">e.g. "sales.invoice".</param>
/// <param name="Amounts">Amount per key the rule uses, e.g. net / tax / gross. Zero skips that line.</param>
/// <param name="SourceModule">Licence code of the caller, e.g. "sales".</param>
public sealed record PostByRuleCommand(
    string RuleCode,
    DateOnly EntryDate,
    string? Reference,
    string Description,
    IReadOnlyDictionary<string, decimal> Amounts,
    string SourceModule);

/// <param name="SourceModule">Licence code of the caller, e.g. "hr".</param>
/// <summary>IdempotencyKey (max 100, e.g. "fa:fa.disposal:&lt;id&gt;"): posting again with the same key returns the first journal.</summary>
public sealed record PostJournalCommand(
    DateOnly EntryDate,
    string? Reference,
    string Description,
    IReadOnlyList<PostingLine> Lines,
    string SourceModule,
    string? IdempotencyKey = null);

/// <summary>Other modules post by account code, not by Ledger's internal ids.</summary>
public sealed record PostingLine(string AccountCode, decimal Debit, decimal Credit, string? Memo = null);

public sealed record PostedJournal(Guid JournalId, long Number);
