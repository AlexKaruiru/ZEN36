using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class CurrencyTests
{
    private static readonly DateOnly Day = new(2026, 12, 18);

    private static Currency Kes() => Currency.Create("kes", "Kenya shilling", 2, isBase: true).Value;

    private static Currency Usd() => Currency.Create("USD", "US dollar", 2, isBase: false).Value;

    private static ExchangeRate ApprovedRate(decimal rate)
    {
        var r = ExchangeRate.Create(Usd(), Kes(), Day, rate).Value;
        r.AutoApprove("maker", "test", DateTimeOffset.UnixEpoch);
        return r;
    }

    [Fact]
    public void Code_is_upper_cased_and_must_be_three_letters()
    {
        Assert.Equal("KES", Kes().Code);
        Assert.Equal(LedgerErrors.CurrencyCodeInvalid, Currency.Create("KE", "x", 2, false).Error);
        Assert.Equal(LedgerErrors.CurrencyCodeInvalid, Currency.Create("K3S", "x", 2, false).Error);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void Decimal_places_must_be_0_to_4(int places) =>
        Assert.Equal(LedgerErrors.CurrencyDecimalsInvalid, Currency.Create("JPY", "Yen", places, false).Error);

    [Fact]
    public void Base_currency_cannot_be_deactivated_others_can()
    {
        Assert.Equal("ledger.base_currency_locked", Kes().Deactivate().Error.Code);

        var usd = Usd();
        Assert.True(usd.Deactivate().IsSuccess);
        Assert.Equal("ledger.currency_already_inactive", usd.Deactivate().Error.Code);
    }

    [Fact]
    public void Round_uses_the_currency_minor_units()
    {
        var jpy = Currency.Create("JPY", "Yen", 0, false).Value;

        Assert.Equal(13m, jpy.Round(12.5m));
        Assert.Equal(12.35m, Kes().Round(12.345m));
    }

    [Fact]
    public void No_rate_for_the_base_currency_or_an_inactive_one()
    {
        var usd = Usd();
        usd.Deactivate();

        Assert.Equal("ledger.rate_for_base", ExchangeRate.Create(Kes(), Kes(), Day, 1m).Error.Code);
        Assert.Equal("ledger.currency_inactive", ExchangeRate.Create(usd, Kes(), Day, 129m).Error.Code);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.123456789")]
    public void Rate_must_be_positive_with_at_most_8_decimals(string rate) =>
        Assert.Equal(LedgerErrors.RateInvalid, ExchangeRate.Create(Usd(), Kes(), Day, decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture)).Error);

    [Fact]
    public void Pending_rate_cannot_convert()
    {
        var rate = ExchangeRate.Create(Usd(), Kes(), Day, 129.5m).Value;

        Assert.Equal(ApprovalStatus.Pending, rate.Status);
        Assert.Equal("ledger.rate_not_approved", rate.ToBase(10m, Kes()).Error.Code);
    }

    [Fact]
    public void Converts_to_base_rounded_to_base_decimals()
    {
        Assert.Equal(1295.00m, ApprovedRate(129.5m).ToBase(10m, Kes()).Value);
        Assert.Equal(1.30m, ApprovedRate(129.5m).ToBase(0.01m, Kes()).Value); // 1.295 -> 1.30
    }

    [Fact]
    public void Correcting_a_rate_needs_approval_again()
    {
        var rate = ApprovedRate(129.5m);

        Assert.True(rate.Correct(130m).IsSuccess);
        Assert.Equal(130m, rate.Rate);
        Assert.Equal(ApprovalStatus.Pending, rate.Status);
        Assert.Equal(LedgerErrors.RateInvalid, rate.Correct(0m).Error);
    }
}
