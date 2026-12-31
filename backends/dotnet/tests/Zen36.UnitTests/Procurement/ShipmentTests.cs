using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Domain;

namespace Zen36.UnitTests.Procurement;

public sealed class ShipmentTests
{
    private static readonly DateOnly Day = new(2027, 4, 1);

    private static ShipmentInput Input(DateOnly? left = null, DateOnly? expected = null, DateOnly? arrived = null, DateOnly? free = null, DateOnly? cleared = null) => new(
        TransportMode.Sea, " Maersk ", "BL-778", null, "Mombasa", null, null, null, null, left, expected, arrived, free, cleared, [], []);

    [Fact]
    public void Needs_an_order() =>
        Assert.Equal("proc.shipment_orders", Shipment.Create("SHP-000001", Input(), [], 2).Error.Code);

    [Theory]
    [InlineData(5, 4, null, null)] // expected before it left
    [InlineData(5, null, 4, null)]
    [InlineData(5, null, 9, 8)] // free days end before it arrives
    public void Dates_follow_each_other(int left, int? expected, int? arrived, int? free) =>
        Assert.Equal("proc.shipment_dates", Shipment.Create("SHP-000001", Input(On(left), On(expected), On(arrived), On(free)), [], 2).Error.Code);

    [Fact]
    public void A_cost_that_is_expected_is_checked_like_a_real_one()
    {
        var input = Input() with { Costs = [new("Duty", 10m, CostBasis.Value), new("Freight", 0.005m, CostBasis.Weight)] };
        Assert.Equal("proc.cost_invalid", Shipment.Create("SHP-000001", input, [], 2).Error.Code);
        Assert.Equal("proc.shipment_papers", Shipment.Create("SHP-000001", Input() with { Papers = [new(" ", null, null)] }, [], 2).Error.Code);
    }

    private static DateOnly? On(int? day) => day is { } d ? Day.AddDays(d) : null;
}

internal sealed class FakeShipments : IShipmentRepository
{
    public Task<IReadOnlyList<Shipment>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Shipment>>([]);

    public Task<Shipment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult<Shipment?>(null);

    public Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<GoodsReceipt>>([]);

    public Task<IReadOnlyList<LandedCost>> ListLandedCostsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<LandedCost>>([]);

    public Task<IReadOnlyList<Shipment>> ListDueAsync(DateOnly to, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Shipment>>([]);

    public void Add(Shipment shipment)
    {
    }
}
