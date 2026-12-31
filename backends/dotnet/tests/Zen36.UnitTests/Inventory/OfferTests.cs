using System.Text.Json;
using System.Text.Json.Serialization;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;

namespace Zen36.UnitTests.Inventory;

public sealed class OfferTests
{
    private static readonly DateOnly Friday = new(2027, 1, 1);

    private static readonly OfferTerms Ten = new("Ten percent off", OfferKind.PercentOff, 10m, null, null, Friday, Friday.AddDays(9), [], null, null, ["SODA"], ["FOOD"]);

    private sealed record Case(
        [property: JsonPropertyName("case")] string Name, List<CaseOffer> Offers, List<CaseLine> Lines, List<Expected?> Expected);

    private sealed record CaseOffer(string Code, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, List<string>? Items, List<string>? Groups);

    private sealed record CaseLine(string Item, string? Group, decimal Quantity, decimal Price, bool Pack);

    private sealed record Expected(string Offer, decimal Discount);

    /// <summary>The same file is run by Java and the till: the three must agree to the cent.</summary>
    [Fact]
    public void Every_shared_case_comes_out_as_agreed()
    {
        using var file = typeof(OfferTests).Assembly.GetManifestResourceStream("contracts/offer-cases.json")!;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        var cases = JsonSerializer.Deserialize<List<Case>>(file, options)!;
        Assert.NotEmpty(cases);
        foreach (var c in cases)
        {
            var offers = c.Offers.Select(o => new OfferRule(o.Code, o.Code, o.Kind, o.Value, o.Quantity, o.FreeQuantity, o.Items ?? [], o.Groups ?? [])).ToList();
            var got = OfferEngine.Apply(offers, c.Lines.Select(l => new OfferLine(l.Item, l.Group, l.Quantity, l.Price, l.Pack)).ToList());
            var wanted = string.Join(" | ", c.Expected.Select(e => e is null ? "none" : $"{e.Offer} {e.Discount:0.00}"));
            Assert.Equal($"{c.Name}: {wanted}", $"{c.Name}: {string.Join(" | ", got.Select(g => g is null ? "none" : $"{g.Offer.Code} {g.Discount:0.00}"))}");
        }
    }

    [Theory]
    [InlineData(OfferKind.PercentOff, 101, null, null)]
    [InlineData(OfferKind.PercentOff, 0, null, null)]
    [InlineData(OfferKind.PercentOff, 10.005, null, null)]
    [InlineData(OfferKind.PercentOff, 10, null, 1)]
    [InlineData(OfferKind.AmountOff, 500, 0, null)]
    [InlineData(OfferKind.SetPrice, 100, 1, null)]
    [InlineData(OfferKind.SetPrice, 100, null, null)]
    [InlineData(OfferKind.BuyGet, 100, 2, null)]
    [InlineData(OfferKind.BuyGet, 150, 2, 1)]
    public void Refuses_a_value_or_count_that_does_not_fit_the_kind(OfferKind kind, decimal value, int? quantity, int? free) =>
        Assert.Equal("inv.offer_value_invalid", Offer.Create("OFF-1", Ten with { Kind = kind, Value = value, Quantity = quantity, FreeQuantity = free }).Error.Code);

    [Fact]
    public void Refuses_a_wrong_time_or_no_name()
    {
        Assert.Equal("inv.offer_time_invalid", Offer.Create("OFF-1", Ten with { LastDay = Friday.AddDays(-1) }).Error.Code);
        Assert.Equal("inv.offer_time_invalid", Offer.Create("OFF-1", Ten with { From = new(17, 0), To = new(17, 0) }).Error.Code);
        Assert.Equal("inv.offer_name_invalid", Offer.Create("OFF-1", Ten with { Name = " " }).Error.Code);
    }

    [Fact]
    public void Runs_once_approved_on_its_days_and_a_stopped_one_does_not_come_back()
    {
        var offer = Offer.Create("OFF-1", Ten with { Days = [DayOfWeek.Friday, DayOfWeek.Saturday] }).Value;
        Assert.Equal((OfferState.Waiting, false), (offer.StateOn(Friday), offer.RunsOn(Friday)));
        Assert.Equal("inv.offer_not_running", offer.Stop("a", DateTimeOffset.UtcNow).Error.Code);

        Assert.True(offer.Approve(new Person("checker"), null, DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal((true, true, false, true, false), (offer.RunsOn(Friday), offer.RunsOn(Friday.AddDays(1)), offer.RunsOn(Friday.AddDays(2)), offer.RunsOn(Friday.AddDays(7)), offer.RunsOn(Friday.AddDays(14))));
        Assert.Equal((OfferState.Coming, OfferState.Running, OfferState.Ended), (offer.StateOn(Friday.AddDays(-1)), offer.StateOn(Friday), offer.StateOn(Friday.AddDays(10))));

        var soda = offer.Scopes.Single(s => s.ItemCode == "SODA");
        Assert.True(offer.Correct(Ten with { Groups = ["DRINKS"] }).IsSuccess);
        Assert.Same(soda, offer.Scopes.Single(s => s.ItemCode == "SODA"));
        Assert.Equal((OfferState.Waiting, "DRINKS"), (offer.StateOn(Friday), offer.Groups.Single()));

        Assert.True(offer.Approve(new Person("checker"), null, DateTimeOffset.UtcNow).IsSuccess);
        Assert.True(offer.Stop("a", DateTimeOffset.UtcNow).IsSuccess);
        Assert.Equal((OfferState.Stopped, false), (offer.StateOn(Friday), offer.RunsOn(Friday)));
        Assert.Equal("inv.offer_stopped", offer.Correct(Ten).Error.Code);
    }

    private sealed record Person(string? UserName) : ICurrentUser
    {
        public bool HasPermission(string permission) => true;
    }
}
