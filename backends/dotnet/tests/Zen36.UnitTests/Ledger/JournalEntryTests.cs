using Zen36.Modules.Ledger.Domain;

namespace Zen36.UnitTests.Ledger;

public sealed class JournalEntryTests
{
    private static readonly Guid Cash = Guid.NewGuid();
    private static readonly Guid Sales = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static JournalLineSpec Dr(Guid account, decimal amount) => new(account, "A", amount, 0, null);

    private static JournalLineSpec Cr(Guid account, decimal amount) => new(account, "B", 0, amount, null);

    [Fact]
    public void Balanced_journal_posts()
    {
        var result = JournalEntry.Post(1, Today, "INV-1", "Cash sale", [Dr(Cash, 100m), Cr(Sales, 100m)], "fin");

        Assert.True(result.IsSuccess);
        Assert.Equal(100m, result.Value.TotalDebit);
        Assert.Equal(result.Value.TotalDebit, result.Value.TotalCredit);
        Assert.Equal(JournalStatus.Posted, result.Value.Status);
        Assert.Equal([1, 2], result.Value.Lines.Select(l => l.LineNo));
    }

    [Fact]
    public void Unbalanced_journal_is_rejected()
    {
        var result = JournalEntry.Post(1, Today, null, "Oops", [Dr(Cash, 100m), Cr(Sales, 99.99m)], "fin");

        Assert.True(result.IsFailure);
        Assert.Equal("ledger.journal_unbalanced", result.Error.Code);
    }

    [Fact]
    public void Single_line_is_rejected() =>
        Assert.Equal("ledger.journal_too_few_lines", JournalEntry.Post(1, Today, null, "x", [Dr(Cash, 1m)], "fin").Error.Code);

    [Theory]
    [InlineData(10, 10)] // both sides on one line
    [InlineData(0, 0)] // neither side
    [InlineData(-5, 0)] // negative
    [InlineData(0.00001, 0)] // more than 4 decimals
    public void Line_must_be_one_sided_positive_with_four_decimals(double debit, double credit)
    {
        var bad = new JournalLineSpec(Cash, "A", (decimal)debit, (decimal)credit, null);
        var result = JournalEntry.Post(1, Today, null, "x", [bad, Cr(Sales, 10m)], "fin");

        Assert.Equal("ledger.line_amount_invalid", result.Error.Code);
    }

    [Fact]
    public void Reverse_swaps_sides_and_marks_original()
    {
        var original = JournalEntry.Post(1, Today, "INV-1", "Cash sale", [Dr(Cash, 250m), Cr(Sales, 250m)], "fin").Value;

        var reversal = original.Reverse(2, Today, null);

        Assert.True(reversal.IsSuccess);
        Assert.Equal(JournalStatus.Reversed, original.Status);
        Assert.Equal(reversal.Value.Id, original.ReversedByJournalId);
        Assert.Equal(original.Id, reversal.Value.ReversesJournalId);
        Assert.Equal(250m, reversal.Value.Lines.Single(l => l.AccountId == Cash).Credit);
        Assert.Equal(250m, reversal.Value.Lines.Single(l => l.AccountId == Sales).Debit);
    }

    [Fact]
    public void Cannot_reverse_twice()
    {
        var original = JournalEntry.Post(1, Today, null, "x", [Dr(Cash, 1m), Cr(Sales, 1m)], "fin").Value;
        original.Reverse(2, Today, null);

        Assert.Equal("ledger.journal_already_reversed", original.Reverse(3, Today, null).Error.Code);
    }
}
