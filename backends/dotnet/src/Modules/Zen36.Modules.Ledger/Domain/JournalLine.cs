using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>One side of a journal. Immutable once posted (also enforced by a database trigger).</summary>
public sealed class JournalLine : Entity
{
    private JournalLine() { } // EF Core

    internal JournalLine(int lineNo, Guid accountId, string accountCode, decimal debit, decimal credit, string? memo)
    {
        LineNo = lineNo;
        AccountId = accountId;
        AccountCode = accountCode;
        Debit = debit;
        Credit = credit;
        Memo = memo;
    }

    public Guid JournalEntryId { get; private set; }

    public int LineNo { get; private set; }

    public Guid AccountId { get; private set; }

    /// <summary>Account code at posting time, kept for audit and reports.</summary>
    public string AccountCode { get; private set; } = string.Empty;

    public decimal Debit { get; private set; }

    public decimal Credit { get; private set; }

    public string? Memo { get; private set; }
}
