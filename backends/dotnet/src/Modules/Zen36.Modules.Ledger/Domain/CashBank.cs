using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>
/// A bank or cash account, tied one-to-one to an Asset GL account. Only the last 4 digits of the real account
/// number are kept (full numbers are sensitive and not needed here). v1: base currency only, because journal
/// lines are kept in base currency; foreign bank accounts need foreign amounts on journal lines (later).
/// </summary>
public sealed partial class BankAccount : AuditableEntity
{
    public const int CodeMaxLength = 20;

    private BankAccount() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? BankName { get; private set; }

    public string? AccountNumberLast4 { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public string GlAccountCode { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static Result<BankAccount> Create(string code, string name, string? bankName, string? accountNumberLast4, string currencyCode, string glAccountCode)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0 || normalized.Length > CodeMaxLength)
        {
            return LedgerErrors.BankCodeInvalid;
        }

        if (string.IsNullOrWhiteSpace(glAccountCode) || string.IsNullOrWhiteSpace(currencyCode))
        {
            return LedgerErrors.BankSetupInvalid;
        }

        var bank = new BankAccount
        {
            Code = normalized,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            GlAccountCode = glAccountCode.Trim(),
            IsActive = true,
        };
        var details = bank.Update(name, bankName, accountNumberLast4);
        return details.IsFailure ? details.Error : bank;
    }

    public Result Update(string name, string? bankName, string? accountNumberLast4)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.BankNameRequired;
        }

        var last4 = string.IsNullOrWhiteSpace(accountNumberLast4) ? null : accountNumberLast4.Trim();
        if (last4 is not null && !Last4().IsMatch(last4))
        {
            return LedgerErrors.BankLast4Invalid;
        }

        Name = name.Trim();
        BankName = string.IsNullOrWhiteSpace(bankName) ? null : bankName.Trim();
        AccountNumberLast4 = last4;
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
        {
            return LedgerErrors.BankAlreadyInState(Code, active: false);
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return LedgerErrors.BankAlreadyInState(Code, active: true);
        }

        IsActive = true;
        return Result.Success();
    }

    [GeneratedRegex("^[0-9]{4}$")]
    private static partial Regex Last4();
}

public enum BankEntryKind
{
    /// <summary>Money in not from a customer invoice (interest, refunds, owner funds): Dr bank, Cr counter account.</summary>
    Receipt,

    /// <summary>Money out not to a supplier bill (bank charges, petty expenses): Dr counter account, Cr bank.</summary>
    Payment,

    /// <summary>Between two of our bank/cash accounts: Dr the other bank, Cr this bank.</summary>
    Transfer,
}

/// <summary>
/// A cash-book entry on one bank account. Maker-checker per the approval policy ("fin.bank_entry"); posts when Approved.
/// </summary>
public sealed class BankEntry : ApprovableEntity
{
    public const string RecordType = "fin.bank_entry";

    private BankEntry() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid BankAccountId { get; private set; }

    public string BankAccountCode { get; private set; } = string.Empty;

    public BankEntryKind Kind { get; private set; }

    public DateOnly EntryDate { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>Receipt/Payment: the other side's GL account. Transfer: the other bank account's GL account.</summary>
    public string CounterAccountCode { get; private set; } = string.Empty;

    /// <summary>Transfer only: the other bank account's code.</summary>
    public string? ToBankAccountCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public Guid? JournalId { get; private set; }

    public bool IsPosted => JournalId is not null;

    public static Result<BankEntry> Create(
        string number, BankAccount bank, BankEntryKind kind, DateOnly entryDate, decimal amount, int currencyDecimals,
        string counterAccountCode, BankAccount? toBank, string description, string? reference)
    {
        if (!bank.IsActive)
        {
            return LedgerErrors.BankInactive(bank.Code);
        }

        if (amount <= 0 || decimal.Round(amount, currencyDecimals) != amount)
        {
            return LedgerErrors.CurrencyAmountInvalid(bank.CurrencyCode, currencyDecimals);
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            return LedgerErrors.BankEntryDescriptionRequired;
        }

        string counter;
        if (kind == BankEntryKind.Transfer)
        {
            if (toBank is null)
            {
                return LedgerErrors.TransferNeedsTargetBank;
            }

            if (toBank.Id == bank.Id || toBank.GlAccountCode == bank.GlAccountCode)
            {
                return LedgerErrors.TransferSameBank;
            }

            if (!toBank.IsActive)
            {
                return LedgerErrors.BankInactive(toBank.Code);
            }

            if (toBank.CurrencyCode != bank.CurrencyCode)
            {
                return LedgerErrors.TransferCurrencyMismatch;
            }

            counter = toBank.GlAccountCode;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(counterAccountCode))
            {
                return LedgerErrors.BankEntryCounterRequired;
            }

            if (counterAccountCode.Trim() == bank.GlAccountCode)
            {
                return LedgerErrors.TransferSameBank;
            }

            counter = counterAccountCode.Trim();
        }

        return new BankEntry
        {
            Number = number,
            BankAccountId = bank.Id,
            BankAccountCode = bank.Code,
            Kind = kind,
            EntryDate = entryDate,
            Amount = amount,
            CounterAccountCode = counter,
            ToBankAccountCode = kind == BankEntryKind.Transfer ? toBank!.Code : null,
            Description = description.Trim(),
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
        };
    }

    /// <summary>The two journal lines (account, debit, credit) for this entry, given the bank's GL account.</summary>
    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines(string bankGlAccountCode) =>
        Kind == BankEntryKind.Receipt
            ? [(bankGlAccountCode, Amount, 0m), (CounterAccountCode, 0m, Amount)]
            : [(CounterAccountCode, Amount, 0m), (bankGlAccountCode, 0m, Amount)];

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(BankEntry copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        BankAccountId = copy.BankAccountId;
        BankAccountCode = copy.BankAccountCode;
        Kind = copy.Kind;
        EntryDate = copy.EntryDate;
        Amount = copy.Amount;
        CounterAccountCode = copy.CounterAccountCode;
        ToBankAccountCode = copy.ToBankAccountCode;
        Description = copy.Description;
        Reference = copy.Reference;
        MarkEdited();
        return Result.Success();
    }

    public Result MarkPosted(Guid journalId)
    {
        if (Status != ApprovalStatus.Approved || IsPosted)
        {
            return LedgerErrors.BankEntryNotPostable(Number);
        }

        JournalId = journalId;
        return Result.Success();
    }
}

/// <summary>
/// One line of the bank's own statement (money in positive, money out negative), matched to at most one
/// journal line on the bank's GL account with the same signed amount. Matched lines are what "reconciled" means.
/// </summary>
public sealed class BankStatementLine : AuditableEntity
{
    private BankStatementLine() { } // EF Core

    public Guid BankAccountId { get; private set; }

    public DateOnly LineDate { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public decimal Amount { get; private set; }

    public Guid? MatchedJournalLineId { get; private set; }

    public bool IsMatched => MatchedJournalLineId is not null;

    public static Result<BankStatementLine> Create(BankAccount bank, DateOnly lineDate, string description, string? reference, decimal amount, int currencyDecimals)
    {
        if (amount == 0 || decimal.Round(amount, currencyDecimals) != amount)
        {
            return LedgerErrors.StatementAmountInvalid;
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            return LedgerErrors.StatementDescriptionRequired;
        }

        return new BankStatementLine
        {
            BankAccountId = bank.Id,
            LineDate = lineDate,
            Description = description.Trim(),
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Amount = amount,
        };
    }

    /// <param name="journalAmount">Debit minus credit of the journal line on the bank's GL account.</param>
    public Result Match(Guid journalLineId, decimal journalAmount)
    {
        if (IsMatched)
        {
            return LedgerErrors.StatementLineAlreadyMatched;
        }

        if (journalAmount != Amount)
        {
            return LedgerErrors.MatchAmountDiffers(Amount, journalAmount);
        }

        MatchedJournalLineId = journalLineId;
        return Result.Success();
    }

    public Result Unmatch()
    {
        if (!IsMatched)
        {
            return LedgerErrors.StatementLineNotMatched;
        }

        MatchedJournalLineId = null;
        return Result.Success();
    }
}

/// <summary>A journal line on a bank's GL account, as reconciliation sees it (signed: debit minus credit).</summary>
/// <param name="Matched">Matched, but to a statement line dated after the day asked for.</param>
public sealed record BookLine(Guid JournalLineId, long JournalNumber, DateOnly EntryDate, string Description, decimal Amount, bool Matched = false);

/// <summary>
/// Auto-match: a statement line matches a book line with the same signed amount dated within
/// <see cref="DayWindow"/> days; only when exactly one candidate fits each way (never a guess between two).
/// </summary>
public static class BankMatcher
{
    public const int DayWindow = 3;

    public static IReadOnlyList<(BankStatementLine Line, BookLine Book)> Suggest(IReadOnlyList<BankStatementLine> statement, IReadOnlyList<BookLine> books)
    {
        bool Fits(BankStatementLine s, BookLine b) => s.Amount == b.Amount && Math.Abs(s.LineDate.DayNumber - b.EntryDate.DayNumber) <= DayWindow;

        var open = statement.Where(s => !s.IsMatched).ToList();
        var result = new List<(BankStatementLine, BookLine)>();
        foreach (var s in open)
        {
            var candidates = books.Where(b => Fits(s, b)).ToList();
            if (candidates.Count != 1)
            {
                continue;
            }

            var book = candidates[0];
            if (open.Count(o => Fits(o, book)) == 1)
            {
                result.Add((s, book));
            }
        }

        return result;
    }
}
