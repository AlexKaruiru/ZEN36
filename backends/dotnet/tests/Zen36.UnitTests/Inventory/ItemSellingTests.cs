using Zen36.Modules.Inventory.Domain;

namespace Zen36.UnitTests.Inventory;

public sealed class ItemSellingTests
{
    private static Item Soda() => Item.Create("SODA", "Soda", "btl", "1200", "5900", null).Value;

    [Fact]
    public void Packs_and_barcodes_are_replaced_and_those_kept_stay_the_same_records()
    {
        var item = Soda();
        Assert.True(item.SetSelling("drinks", 58m, "v16", ["abc-1", "2"], [new("Crate", 24m, null, ["24"]), new("Six", 6m, 330m, [])]).IsSuccess);
        Assert.Equal(("DRINKS", 58m, "V16"), (item.GroupCode, item.Price, item.TaxCode));
        Assert.Equal([("ABC-1", null), ("2", null), ("24", "Crate")], item.Barcodes.Select(b => (b.Code, b.Pack)).ToList());
        Assert.Equal([1392m, 330m], item.Packs.Select(p => p.PriceWith(item.Price)!.Value));

        var (crate, barcode) = (item.Packs[0], item.Barcodes[2]);
        Assert.True(item.SetSelling(null, null, null, ["24"], [new("Crate", 12m, null, [])]).IsSuccess);
        Assert.Same(crate, item.Packs.Single());
        Assert.Same(barcode, item.Barcodes.Single());
        Assert.Equal((12m, null, null), (crate.Quantity, barcode.Pack, crate.PriceWith(item.Price)));
    }

    [Theory]
    [InlineData(0, 24, "Crate", "1", "inv.price_invalid")]
    [InlineData(1.005, 24, "Crate", "1", "inv.price_invalid")]
    [InlineData(58, 0, "Crate", "1", "inv.pack_invalid")]
    [InlineData(58, 0.0001, "Crate", "1", "inv.pack_invalid")]
    [InlineData(58, 24, "BTL", "1", "inv.pack_invalid")] // the unit's own name
    [InlineData(58, 24, " ", "1", "inv.pack_invalid")]
    [InlineData(58, 24, "Crate", "7", "inv.barcode_invalid")] // the unit has it already
    [InlineData(58, 24, "Crate", "1 2", "inv.barcode_invalid")]
    public void Refuses_what_a_till_could_not_use(decimal price, decimal size, string pack, string barcode, string error) =>
        Assert.Equal(error, Soda().SetSelling(null, price, null, ["7"], [new(pack, size, null, [barcode])]).Error.Code);
}
