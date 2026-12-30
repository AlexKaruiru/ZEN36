using Zen36.Modules.Procurement.Domain;

namespace Zen36.UnitTests.Procurement;

public sealed class LandedCostTests
{
    private static readonly LandedGoods Tv = new("TV", "Television", 10m, 300_000m, 10m);
    private static readonly LandedGoods Cable = new("CABLE", "Cable", 100m, 20_000m, 0.5m);

    private static CostInput Cost(decimal amount, CostBasis basis, string? item = null) => new("Freight", amount, basis, item);

    [Fact]
    public void Costs_are_shared_by_value_quantity_weight_or_borne_by_one_item()
    {
        Assert.Equal([30_000m, 2_000m], LandedCost.Share([Tv, Cable], [Cost(32_000m, CostBasis.Value)], 2).Value);
        Assert.Equal([1_000m, 10_000m], LandedCost.Share([Tv, Cable], [Cost(11_000m, CostBasis.Quantity)], 2).Value);
        Assert.Equal([14_000m, 7_000m], LandedCost.Share([Tv, Cable], [Cost(21_000m, CostBasis.Weight)], 2).Value);
        Assert.Equal([500m, 0m], LandedCost.Share([Tv, Cable], [Cost(500m, CostBasis.Value, " tv ")], 2).Value);
    }

    [Fact]
    public void Shares_add_up_to_the_last_cent()
    {
        var goods = new[] { "A", "B", "C" }.Select(c => new LandedGoods(c, c, 1m, 10m, null)).ToList();
        var shares = LandedCost.Share(goods, [Cost(100m, CostBasis.Quantity), Cost(0.01m, CostBasis.Value)], 2).Value;
        Assert.Equal(100.01m, shares.Sum());
        Assert.All(shares, s => Assert.InRange(s, 33.33m, 33.35m));
    }

    [Fact]
    public void What_cannot_be_shared_is_refused_with_why()
    {
        string Refused(LandedGoods goods, CostInput cost) => LandedCost.Share([goods], [cost], 2).Error.Code;
        Assert.Equal("proc.weight_missing", Refused(Tv with { UnitWeight = null }, Cost(1m, CostBasis.Weight)));
        Assert.Equal("proc.no_value_to_share_by", Refused(Tv with { Value = 0m }, Cost(1m, CostBasis.Value)));
        Assert.Equal("proc.cost_item_not_received", Refused(Tv, Cost(1m, CostBasis.Value, "RADIO")));
        Assert.Equal("proc.cost_invalid", Refused(Tv, Cost(0.001m, CostBasis.Value)));
        Assert.Equal("proc.costs_required", LandedCost.Share([Tv], [], 2).Error.Code);
    }
}
