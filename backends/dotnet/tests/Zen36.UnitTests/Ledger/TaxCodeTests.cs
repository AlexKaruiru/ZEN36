using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Ledger;

public sealed class TaxCodeTests
{
    private static decimal D(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static TaxCode Approved(TaxCode tax)
    {
        tax.AutoApprove("maker", "test", Now);
        return tax;
    }

    private static TaxCode Vat16() => Approved(TaxCode.Create(" vat16 ", " VAT 16% ", 16m, "2200", "1300").Value);

    [Fact]
    public void New_code_is_active_upper_case_and_trimmed()
    {
        var tax = Vat16();

        Assert.Equal("VAT16", tax.Code);
        Assert.Equal("VAT 16%", tax.Name);
        Assert.True(tax.IsActive);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(16.00001)]
    public void Bad_rates_are_refused(decimal rate) =>
        Assert.Equal(LedgerErrors.TaxRateInvalid, TaxCode.Create("X", "x", rate, "2200", "1300").Error);

    [Fact]
    public void Code_and_name_are_required()
    {
        Assert.Equal(LedgerErrors.TaxCodeInvalid, TaxCode.Create(" ", "x", 0, null, null).Error);
        Assert.Equal(LedgerErrors.TaxCodeInvalid, TaxCode.Create(new string('A', 21), "x", 0, null, null).Error);
        Assert.Equal(LedgerErrors.TaxNameRequired, TaxCode.Create("X", " ", 0, null, null).Error);
    }

    [Fact]
    public void Positive_rate_needs_both_accounts_zero_rate_needs_none()
    {
        Assert.Equal(LedgerErrors.TaxAccountsRequired, TaxCode.Create("X", "x", 16, "2200", " ").Error);
        Assert.True(TaxCode.Create("EXEMPT", "Exempt", 0, null, null).IsSuccess);
    }

    [Theory]
    [InlineData("100", false, "100", "16", "116")]
    [InlineData("116", true, "100", "16", "116")]
    [InlineData("0.03", false, "0.03", "0", "0.03")]        // 0.0048 rounds to 0.00
    [InlineData("0.04", false, "0.04", "0.01", "0.05")]     // 0.0064 rounds to 0.01
    [InlineData("10", true, "8.62", "1.38", "10")]          // 1.3793 -> 1.38; net is the rest
    [InlineData("0", true, "0", "0", "0")]
    public void Calculate_splits_and_always_adds_up(string amount, bool inclusive, string net, string tax, string gross)
    {
        var split = Vat16().Calculate(D(amount), inclusive).Value;

        Assert.Equal(new TaxBreakdown(D(net), D(tax), D(gross)), split);
        Assert.Equal(split.Gross, split.Net + split.Tax);
    }

    [Fact]
    public void Midpoint_rounds_away_from_zero()
    {
        var half = Approved(TaxCode.Create("H", "half", 50m, "2200", "1300").Value);

        Assert.Equal(0.01m, half.Calculate(0.01m, false).Value.Tax); // 0.005 -> 0.01
    }

    [Fact]
    public void Negative_or_sub_cent_amounts_are_refused()
    {
        Assert.Equal(LedgerErrors.TaxAmountInvalid, Vat16().Calculate(-1, false).Error);
        Assert.Equal(LedgerErrors.TaxAmountInvalid, Vat16().Calculate(1.001m, true).Error);
    }

    [Fact]
    public void Inactive_code_cannot_calculate_and_state_changes_conflict_when_repeated()
    {
        var tax = Vat16();

        Assert.True(tax.Deactivate().IsSuccess);
        Assert.Equal("ledger.tax_code_already_inactive", tax.Deactivate().Error.Code);
        Assert.Equal(LedgerErrors.TaxCodeInactive("VAT16"), tax.Calculate(100, false).Error);

        Assert.True(tax.Activate().IsSuccess);
        Assert.Equal("ledger.tax_code_already_active", tax.Activate().Error.Code);
        Assert.True(tax.Calculate(100, false).IsSuccess);
    }

    [Fact]
    public void New_code_is_pending_and_cannot_calculate_until_approved()
    {
        var tax = TaxCode.Create("VAT16", "VAT", 16m, "2200", "1300").Value;

        Assert.Equal(ApprovalStatus.Pending, tax.Status);
        Assert.Equal("ledger.tax_code_not_approved", tax.Calculate(100, false).Error.Code);
    }

    [Fact]
    public void Rename_needs_approval_again()
    {
        var tax = Vat16();

        Assert.True(tax.Rename("VAT standard").IsSuccess);
        Assert.Equal(ApprovalStatus.Pending, tax.Status);
        Assert.Equal("VAT standard", tax.Name);
    }
}
