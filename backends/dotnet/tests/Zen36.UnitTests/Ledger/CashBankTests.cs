using Zen36.Modules.Ledger.Domain;

namespace Zen36.UnitTests.Ledger;

public sealed class CashBankTests
{
    private static readonly DateOnly Day = new(2026, 12, 10);

    private static BankAccount Bank(string code = "KCB", string gl = "1010") => BankAccount.Create(code, "Main account", "KCB", "1234", "KES", gl).Value;

    private static BankEntry Entry(BankEntryKind kind, string counter = "6500", BankAccount? to = null) =>
        BankEntry.Create("BNK-000001", Bank(), kind, Day, 250, 2, counter, to, "Bank charges", null).Value;

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    public void Only_four_digits_of_the_account_number_are_kept(string last4) =>
        Assert.Equal(LedgerErrors.BankLast4Invalid, BankAccount.Create("KCB", "Main", null, last4, "KES", "1010").Error);

    [Fact]
    public void Receipt_debits_bank_payment_credits_bank()
    {
        Assert.Equal([("1010", 250m, 0m), ("4900", 0m, 250m)], Entry(BankEntryKind.Receipt, "4900").JournalLines("1010"));
        Assert.Equal([("6500", 250m, 0m), ("1010", 0m, 250m)], Entry(BankEntryKind.Payment).JournalLines("1010"));
    }

    [Fact]
    public void Transfer_debits_the_other_bank()
    {
        var entry = Entry(BankEntryKind.Transfer, to: Bank("EQUITY", "1020"));

        Assert.Equal("EQUITY", entry.ToBankAccountCode);
        Assert.Equal([("1020", 250m, 0m), ("1010", 0m, 250m)], entry.JournalLines("1010"));
    }

    [Fact]
    public void Transfer_rules()
    {
        var usd = BankAccount.Create("USDACC", "Dollar", null, null, "USD", "1030").Value;

        Assert.Equal(LedgerErrors.TransferNeedsTargetBank, BankEntry.Create("B", Bank(), BankEntryKind.Transfer, Day, 1, 2, "", null, "x", null).Error);
        Assert.Equal(LedgerErrors.TransferSameBank, BankEntry.Create("B", Bank(), BankEntryKind.Transfer, Day, 1, 2, "", Bank("OTHER"), "x", null).Error);
        Assert.Equal(LedgerErrors.TransferCurrencyMismatch, BankEntry.Create("B", Bank(), BankEntryKind.Transfer, Day, 1, 2, "", usd, "x", null).Error);
        Assert.Equal(LedgerErrors.TransferSameBank, BankEntry.Create("B", Bank(), BankEntryKind.Payment, Day, 1, 2, "1010", null, "x", null).Error);
    }

    [Fact]
    public void Statement_line_matches_only_the_same_signed_amount_once()
    {
        var line = BankStatementLine.Create(Bank(), Day, "CHG", null, -250m, 2).Value;
        var journalLine = Guid.CreateVersion7();

        Assert.Equal("ledger.match_amount_differs", line.Match(journalLine, 250m).Error.Code);
        Assert.True(line.Match(journalLine, -250m).IsSuccess);
        Assert.Equal(LedgerErrors.StatementLineAlreadyMatched, line.Match(Guid.CreateVersion7(), -250m).Error);
        Assert.True(line.Unmatch().IsSuccess);
        Assert.False(line.IsMatched);
        Assert.Equal(LedgerErrors.StatementAmountInvalid, BankStatementLine.Create(Bank(), Day, "x", null, 0m, 2).Error);
    }

    [Fact]
    public void Auto_match_pairs_only_unambiguous_lines_within_three_days()
    {
        var bank = Bank();
        var s1 = BankStatementLine.Create(bank, Day, "Deposit", null, 1000m, 2).Value;
        var s2 = BankStatementLine.Create(bank, Day, "Charge", null, -50m, 2).Value;
        var s3 = BankStatementLine.Create(bank, Day, "Charge", null, -50m, 2).Value;
        var s4 = BankStatementLine.Create(bank, Day, "Late", null, 70m, 2).Value;

        BookLine[] books =
        [
            new(Guid.CreateVersion7(), 1, Day.AddDays(-2), "Receipt", 1000m), // fits s1
            new(Guid.CreateVersion7(), 2, Day, "Charge", -50m),               // two statement lines fit: ambiguous
            new(Guid.CreateVersion7(), 3, Day.AddDays(-4), "Old", 70m),        // 4 days apart: too far
        ];

        var pairs = BankMatcher.Suggest([s1, s2, s3, s4], books);

        Assert.Single(pairs);
        Assert.Same(s1, pairs[0].Line);
        Assert.Equal(1L, pairs[0].Book.JournalNumber);
    }
}
