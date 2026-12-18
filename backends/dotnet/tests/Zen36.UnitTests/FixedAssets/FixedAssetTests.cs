using Zen36.Modules.FixedAssets.Domain;

namespace Zen36.UnitTests.FixedAssets;

public sealed class FixedAssetTests
{
    private static readonly DateOnly Jan = new(2027, 1, 1);

    private static AssetCategory Category(DepreciationMethod method = DepreciationMethod.StraightLine, int? life = 7, decimal? rate = null) =>
        AssetCategory.Create("veh", "Vehicles", method, life, rate, "1500", "1590", "6500", "7900").Value;

    private static FixedAsset Asset(AssetCategory? category = null, decimal cost = 1000m, decimal residual = 100m, decimal opening = 0m, DateOnly? depreciatedTo = null, bool posted = true)
    {
        var asset = FixedAsset.Create(
            "FA-000001", category ?? Category(), "Truck", null, null, null,
            new AssetTerms(new DateOnly(2027, 1, 15), cost, residual, "1010", null, opening, depreciatedTo), 2).Value;
        if (posted)
        {
            asset.AutoApprove("dev.user", "test", DateTimeOffset.UtcNow);
            Assert.True(asset.MarkPosted(Guid.CreateVersion7()).IsSuccess);
        }

        return asset;
    }

    [Fact]
    public void Straight_line_last_month_takes_the_rounding_rest()
    {
        var rows = Asset().Project(Jan.AddMonths(20), 2);

        Assert.Equal(7, rows.Count); // life 7 months, nothing after
        Assert.All(rows.Take(6), r => Assert.Equal(128.57m, r.Charge));
        Assert.Equal(128.58m, rows[^1].Charge);
        Assert.Equal(100m, rows[^1].NetBookValue); // down to residual exactly
    }

    [Fact]
    public void Reducing_balance_charges_on_net_book_value()
    {
        var asset = Asset(Category(DepreciationMethod.ReducingBalance, null, 12m), cost: 1200m, residual: 0m);

        var rows = asset.Project(Jan.AddMonths(1), 2);

        Assert.Equal([12m, 11.88m], rows.Select(r => r.Charge));
    }

    [Fact]
    public void A_run_catches_up_missed_months_and_posts_per_account_pair()
    {
        var run = DepreciationRun.Create(Jan.AddMonths(2), [Asset(), Asset(posted: false)], 2).Value;

        var line = Assert.Single(run.Lines); // the unposted asset is not in service
        Assert.Equal(385.71m, line.Amount); // Jan + Feb + Mar
        Assert.Equal("DEP-2027-03", run.Number);
        Assert.Equal(new DateOnly(2027, 3, 31), run.JournalDate);
        Assert.Equal([("6500", 385.71m, 0m), ("1590", 0m, 385.71m)], run.JournalLines());
    }

    [Fact]
    public void Nothing_to_depreciate_and_months_must_be_firsts()
    {
        Assert.Equal("fa.nothing_to_depreciate", DepreciationRun.Create(Jan, [Asset(posted: false)], 2).Error.Code);
        Assert.Equal(FaErrors.MonthInvalid, DepreciationRun.Create(new DateOnly(2027, 1, 31), [Asset()], 2).Error);
    }

    [Fact]
    public void Applying_depreciation_moves_the_asset_on()
    {
        var asset = Asset();

        Assert.True(asset.ApplyDepreciation(Jan, 128.57m).IsSuccess);

        Assert.Equal(871.43m, asset.NetBookValue);
        Assert.Equal(128.57m, asset.Project(Jan.AddMonths(1), 2).Single().Charge);
        Assert.Equal("fa.depreciation_too_large", asset.ApplyDepreciation(Jan.AddMonths(1), 900m).Error.Code);
    }

    [Fact]
    public void Taken_on_asset_carries_opening_depreciation_and_continues_the_schedule()
    {
        var asset = Asset(opening: 300m, depreciatedTo: Jan.AddMonths(1));

        Assert.Equal([("1500", 1000m, 0m), ("1590", 0m, 300m), ("1010", 0m, 700m)], asset.AcquisitionLines());
        var next = asset.Project(Jan.AddMonths(2), 2).Single();
        Assert.Equal(Jan.AddMonths(2), next.Month);
        Assert.Equal(128.57m, next.Charge);
        Assert.Equal(FaErrors.AssetDatesInvalid, FixedAsset.Create(
            "FA-2", Category(), "x", null, null, null, new AssetTerms(Jan, 1000m, 0m, "1010", null, 300m, null), 2).Error);
    }

    [Theory]
    [InlineData(500, "7900", "128.57", "0")]  // NBV 371.43 at a sale of 500: gain 128.57
    [InlineData(0, "7900", "0", "371.43")]    // written off: loss = NBV
    public void Disposal_books_gain_or_loss(int proceeds, string disposalAccount, string gain, string loss)
    {
        var asset = Asset();
        asset.ApplyDepreciation(Jan.AddMonths(4), 628.57m);
        var disposal = AssetDisposal.Create("DSP-1", asset, new DateOnly(2027, 6, 10), proceeds, proceeds > 0 ? "1010" : null, "Sold", 2).Value;

        var lines = disposal.JournalLines(asset);

        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Contains(("1500", 0m, 1000m), lines);
        Assert.Contains(("1590", 628.57m, 0m), lines);
        Assert.Contains(lines, l => l.Account == disposalAccount && l.Credit == decimal.Parse(gain, System.Globalization.CultureInfo.InvariantCulture) && l.Debit == decimal.Parse(loss, System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(disposal.Apply(asset).IsSuccess);
        Assert.True(asset.IsDisposed);
        Assert.Empty(asset.Project(Jan.AddMonths(12), 2));
    }

    [Fact]
    public void Disposal_needs_depreciation_up_to_the_month_before()
    {
        var asset = Asset();

        Assert.Equal("fa.depreciation_due", AssetDisposal.Create("DSP-1", asset, new DateOnly(2027, 3, 5), 0, null, "Scrapped", 2).Error.Code);
        Assert.Equal(FaErrors.ProceedsAccountRequired, AssetDisposal.Create("DSP-1", asset, Jan, 10m, null, "Sold", 2).Error);
        Assert.Equal("fa.asset_not_in_service", AssetDisposal.Create("DSP-1", Asset(posted: false), Jan, 0, null, "x", 2).Error.Code);
    }

    [Fact]
    public void Category_terms_and_posting_rules()
    {
        Assert.Equal(FaErrors.MethodTermsInvalid, AssetCategory.Create("C", "x", DepreciationMethod.StraightLine, null, 10m, "1", "2", "3", "4").Error);
        Assert.Equal(FaErrors.MethodTermsInvalid, AssetCategory.Create("C", "x", DepreciationMethod.ReducingBalance, null, 150m, "1", "2", "3", "4").Error);
        Assert.Equal("fa.not_postable", Asset(posted: false).MarkPosted(Guid.CreateVersion7()).Error.Code);
        Assert.Equal("fa.asset_posted", Asset().Correct(new AssetTerms(Jan, 1m, 0m, "1010", null, 0m, null), 2).Error.Code);
    }
}
