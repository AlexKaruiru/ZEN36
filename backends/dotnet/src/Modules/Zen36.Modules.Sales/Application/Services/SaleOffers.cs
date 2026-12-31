using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Domain;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>
/// The offers of the shop on quotes and orders. Offers are with tax and in the base currency, prices here are before tax: what an offer takes off is
/// turned into a lower unit price, so delivery, invoice and return still work with one price.
/// </summary>
// Not yet: packs, offers in another currency.
public sealed class SaleOffers(IOffers offers, IItemSelling items, ITaxCodeList taxCodes, IBaseCurrency baseCurrency)
{
    /// <summary>Those of a day, with the items of their groups. Offers for some hours are for the shop only.</summary>
    public async Task<IReadOnlyList<OfferRule>> ForAsync(string currency, DateOnly date, CancellationToken ct)
    {
        if (await baseCurrency.GetCodeAsync(ct) != currency)
        {
            return [];
        }

        var rules = (await offers.OnAsync(date, ct)).Where(o => o.From is null && o.To is null).Select(o => o.Rule).OrderBy(o => o.Code, StringComparer.Ordinal).ToList();
        if (rules.All(r => r.Groups.Count == 0))
        {
            return rules;
        }

        var byGroup = (await items.ListAsync(null, ct)).Where(i => i.GroupCode is not null).ToLookup(i => i.GroupCode!, i => i.ItemCode);
        return rules
            .Select(r => r.Groups.Count == 0 ? r : r with { Items = [.. r.Items.Concat(r.Groups.SelectMany(g => byGroup[g])).Distinct().Order(StringComparer.Ordinal)], Groups = [] })
            .Where(r => r.Items.Count > 0 || rules.Single(o => o.Code == r.Code).Groups.Count == 0) // a group without items is not everything
            .ToList();
    }

    /// <summary>The offers of the day, for lines at the price the customer normally pays: a price that was agreed for this sale gets none on top.</summary>
    public async Task<IReadOnlyList<OrderLineInput>> TakeOffAsync(IReadOnlyList<OrderLineInput> lines, string currency, DateOnly date, CancellationToken ct)
    {
        var rules = await ForAsync(currency, date, ct);
        if (rules.Count == 0)
        {
            return lines;
        }

        var rates = (await taxCodes.ListUsableAsync(ct)).ToDictionary(t => t.Code, t => t.Rate, StringComparer.OrdinalIgnoreCase);
        var open = lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemCode) && l.AgreedPrice == LinePrice.After(l.Price, l.DiscountPercent)).ToList();
        var applied = OfferEngine.Apply(rules, open.ConvertAll(l => new OfferLine(l.ItemCode!.Trim().ToUpperInvariant(), null, l.Quantity, Cents(l.AgreedPrice!.Value * WithTax(l, rates)), false)));
        return [.. lines.Select(l =>
        {
            var i = open.FindIndex(o => ReferenceEquals(o, l));
            if (i < 0 || applied[i] is not { } offer)
            {
                return l;
            }

            var price = l.AgreedPrice!.Value - (offer.Discount / l.Quantity / WithTax(l, rates));
            return l with { Offer = new LineOfferPrice(offer.Offer.Code, offer.Offer.Name, Math.Max(0, decimal.Round(price, 6, MidpointRounding.AwayFromZero))) };
        })];
    }

    /// <summary>What was quoted stays, also when the offer has ended since: for the same item, quantity and price.</summary>
    public static IReadOnlyList<OrderLineInput> AsQuoted(IReadOnlyList<OrderLineInput> lines, SalesQuote quote)
    {
        var quoted = quote.Lines.Where(l => l.OfferCode is not null).ToList();
        return [.. lines.Select(l =>
        {
            var same = quoted.Find(q => q.ItemCode == l.ItemCode?.Trim().ToUpperInvariant() && q.Quantity == l.Quantity && q.BasePrice == l.Price && q.DiscountPercent == l.DiscountPercent);
            if (same is null)
            {
                return l;
            }

            quoted.Remove(same);
            return l with { Offer = new LineOfferPrice(same.OfferCode!, same.OfferName!, same.UnitPrice) };
        })];
    }

    private static decimal WithTax(OrderLineInput line, Dictionary<string, decimal> rates) =>
        1 + ((line.TaxCode is { } code ? rates.GetValueOrDefault(code.Trim()) : 0) / 100);

    private static decimal Cents(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}
