using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

public enum JournalStatus
{
    Posted,
    Reversed,
}

/// <summary>Input for one journal line, already resolved to an account.</summary>
public sealed record JournalLineSpec(Guid AccountId, string AccountCode, decimal Debit, decimal Credit, string? Memo);

/// <summary>
/// A posted, balanced journal entry. Audited: CreatedBy/CreatedAt is who posted it and when.
/// Created only through <see cref="Post"/>; never edited or deleted.
/// Mistakes are fixed with <see cref="Reverse"/>, which posts an equal and opposite entry.
/// </summary>
public sealed class JournalEntry : AuditableEntity
{
    private readonly List<JournalLine> _lines = [];

    private JournalEntry() { } // EF Core

    public long Number { get; private set; }

    public DateOnly EntryDate { get; private set; }

    public string? Reference { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public JournalStatus Status { get; private set; }

    public Guid? ReversesJournalId { get; private set; }

    public Guid? ReversedByJournalId { get; private set; }

    /// <summary>Module that asked for the posting (fin, hr, proc…).</summary>
    public string SourceModule { get; private set; } = string.Empty;

    /// <summary>Set by other modules so a retried post returns this journal instead of posting twice.</summary>
    public string? IdempotencyKey { get; private set; }

    public IReadOnlyList<JournalLine> Lines => _lines;

    public decimal TotalDebit => _lines.Sum(l => l.Debit);

    public decimal TotalCredit => _lines.Sum(l => l.Credit);

    public static Result<JournalEntry> Post(
        long number,
        DateOnly entryDate,
        string? reference,
        string description,
        IReadOnlyList<JournalLineSpec> lines,
        string sourceModule,
        string? idempotencyKey = null)
    {
        if (lines.Count < 2)
        {
            return LedgerErrors.JournalTooFewLines;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var oneSided = (line.Debit > 0 && line.Credit == 0) || (line.Credit > 0 && line.Debit == 0);
            if (!oneSided || line.Debit < 0 || line.Credit < 0 || !HasAtMostFourDecimals(line.Debit) || !HasAtMostFourDecimals(line.Credit))
            {
                return LedgerErrors.LineAmountInvalid(i + 1);
            }
        }

        var debit = lines.Sum(l => l.Debit);
        var credit = lines.Sum(l => l.Credit);
        if (debit != credit)
        {
            return LedgerErrors.JournalUnbalanced(debit, credit);
        }

        if (debit == 0)
        {
            return LedgerErrors.JournalZeroTotal;
        }

        var entry = new JournalEntry
        {
            Number = number,
            EntryDate = entryDate,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Description = description.Trim(),
            Status = JournalStatus.Posted,
            SourceModule = sourceModule,
            IdempotencyKey = idempotencyKey,
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            entry._lines.Add(new JournalLine(i + 1, l.AccountId, l.AccountCode, l.Debit, l.Credit, l.Memo));
        }

        return entry;
    }

    /// <summary>Posts the mirror image of this entry (debits and credits swapped) and marks this one Reversed.</summary>
    public Result<JournalEntry> Reverse(long number, DateOnly entryDate, string? description)
    {
        if (Status == JournalStatus.Reversed)
        {
            return LedgerErrors.JournalAlreadyReversed;
        }

        var mirrored = _lines
            .Select(l => new JournalLineSpec(l.AccountId, l.AccountCode, l.Credit, l.Debit, l.Memo))
            .ToList();

        var result = Post(number, entryDate, Reference, description ?? $"Reversal of journal {Number}", mirrored, SourceModule);
        if (result.IsFailure)
        {
            return result;
        }

        result.Value.ReversesJournalId = Id;
        Status = JournalStatus.Reversed;
        ReversedByJournalId = result.Value.Id;
        return result;
    }

    private static bool HasAtMostFourDecimals(decimal value) => decimal.Round(value, 4) == value;
}
