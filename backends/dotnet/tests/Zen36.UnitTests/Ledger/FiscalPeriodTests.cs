using Zen36.Modules.Ledger.Domain;

namespace Zen36.UnitTests.Ledger;

public sealed class FiscalPeriodTests
{
    private static readonly DateOnly Dec1 = new(2026, 12, 1);
    private static readonly DateOnly Dec31 = new(2026, 12, 31);

    private static FiscalPeriod December() => FiscalPeriod.Create("2026-12", Dec1, Dec31).Value;

    [Fact]
    public void New_period_is_open_and_trimmed()
    {
        var period = FiscalPeriod.Create("  2026-12 ", Dec1, Dec31);

        Assert.True(period.IsSuccess);
        Assert.Equal("2026-12", period.Value.Code);
        Assert.Equal(FiscalPeriodStatus.Open, period.Value.Status);
    }

    [Fact]
    public void One_day_period_is_allowed() => Assert.True(FiscalPeriod.Create("D1", Dec1, Dec1).IsSuccess);

    [Fact]
    public void End_before_start_is_refused() =>
        Assert.Equal(LedgerErrors.PeriodDatesInvalid, FiscalPeriod.Create("X", Dec31, Dec1).Error);

    [Fact]
    public void Code_is_required() =>
        Assert.Equal(LedgerErrors.PeriodCodeRequired, FiscalPeriod.Create(" ", Dec1, Dec31).Error);

    [Fact]
    public void Close_then_close_again_conflicts()
    {
        var period = December();

        Assert.True(period.Close().IsSuccess);
        Assert.Equal(FiscalPeriodStatus.Closed, period.Status);
        Assert.Equal("ledger.period_already_closed", period.Close().Error.Code);
    }

    [Fact]
    public void Reopen_only_a_closed_period()
    {
        var period = December();
        Assert.Equal("ledger.period_already_open", period.Reopen().Error.Code);

        period.Close();
        Assert.True(period.Reopen().IsSuccess);
        Assert.Equal(FiscalPeriodStatus.Open, period.Status);
    }

    [Theory]
    [InlineData(2026, 12, 1, false)]  // first day
    [InlineData(2026, 12, 31, false)] // last day
    [InlineData(2026, 12, 15, false)]
    [InlineData(2026, 11, 30, true)]  // day before
    [InlineData(2027, 1, 1, true)]    // day after
    public void Closed_period_blocks_posting_only_inside_its_dates(int y, int m, int d, bool allowed)
    {
        var period = December();
        period.Close();

        var result = FiscalPeriod.EnsureCanPost(period, new DateOnly(y, m, d));

        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal("ledger.period_closed", result.Error.Code);
        }
    }

    [Fact]
    public void Open_period_or_no_period_allows_posting()
    {
        Assert.True(FiscalPeriod.EnsureCanPost(December(), Dec1).IsSuccess);
        Assert.True(FiscalPeriod.EnsureCanPost(null, Dec1).IsSuccess);
    }
}
