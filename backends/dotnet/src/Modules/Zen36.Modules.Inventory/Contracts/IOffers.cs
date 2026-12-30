namespace Zen36.Modules.Inventory.Contracts;

/// <summary>The offers of the shop, for modules that sell. What a basket gets: <see cref="OfferEngine"/>.</summary>
public interface IOffers
{
    /// <summary>Approved offers that run on this day of the week, with the hours in which they do.</summary>
    Task<IReadOnlyList<OfferOfDay>> OnAsync(DateOnly day, CancellationToken cancellationToken);
}

/// <param name="From">Null: from the start of the day.</param>
/// <param name="To">Until just before this time; null: the whole day.</param>
public sealed record OfferOfDay(OfferRule Rule, TimeOnly? From, TimeOnly? To)
{
    public bool RunsAt(TimeOnly time) => (From is null || time >= From) && (To is null || time < To);
}

public enum OfferKind
{
    /// <summary>Value percent off each line, packs too.</summary>
    PercentOff,

    /// <summary>Value off each unit.</summary>
    AmountOff,

    /// <summary>Quantity units, of the same or different items, for value together.</summary>
    SetPrice,

    /// <summary>For every quantity units, freeQuantity more at value percent off (100: free): the cheapest ones.</summary>
    BuyGet,
}

/// <param name="Value">Money is with tax, as shelf prices are.</param>
/// <param name="Quantity">Percent and amount off: from this many on the line; null: any.</param>
/// <param name="Items">With <paramref name="Groups"/>: what it is for. Both empty: everything.</param>
public sealed record OfferRule(
    string Code, string Name, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, IReadOnlyCollection<string> Items, IReadOnlyCollection<string> Groups);

/// <param name="IsPack">Packs have a price of their own: only a percentage comes off.</param>
public sealed record OfferLine(string ItemCode, string? GroupCode, decimal Quantity, decimal UnitPrice, bool IsPack);

public sealed record LineOffer(OfferRule Offer, decimal Discount);

/// <summary>
/// What a basket gets. No database and no clock, as the till works it out in the browser too: the cases in contracts/offer-cases.json are
/// run by .NET, Java and the frontend. Each line gets one offer at most, the one that saves most; a set takes its lines
/// only when it saves more than they do by themselves. Equal: the first code.
/// </summary>
public static class OfferEngine
{
    /// <summary>A line of more units is a wholesale order, not a set of offers.</summary>
    public const int MaxUnits = 10_000;

    /// <returns>For each line its offer, or null.</returns>
    public static IReadOnlyList<LineOffer?> Apply(IReadOnlyList<OfferRule> offers, IReadOnlyList<OfferLine> lines)
    {
        var sorted = offers.OrderBy(o => o.Code, StringComparer.Ordinal).ToList();
        var own = lines.Select(l => sorted.Select(o => new LineOffer(o, OwnSaving(o, l))).Where(o => o.Discount > 0).MaxBy(o => o.Discount)).ToList();
        var result = new LineOffer?[lines.Count];
        var taken = new bool[lines.Count];
        var sets = sorted.Where(IsSet).ToList();
        while (sets.Count > 0)
        {
            var best = sets
                .Select(o => (Offer: o, Shares: SetSavings(o, lines, taken)))
                .Select(s => (s.Offer, s.Shares, Gain: s.Shares.Sum(x => x.Saving - (own[x.Line]?.Discount ?? 0))))
                .MaxBy(s => s.Gain);
            if (best.Gain <= 0)
            {
                break;
            }

            foreach (var (line, saving) in best.Shares)
            {
                taken[line] = true;
                result[line] = saving > 0 ? new LineOffer(best.Offer, saving) : null;
            }

            sets.Remove(best.Offer);
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (!taken[i])
            {
                result[i] = own[i];
            }
        }

        return result;
    }

    private static bool IsSet(OfferRule o) => o.Kind is OfferKind.SetPrice or OfferKind.BuyGet;

    private static bool IsFor(OfferRule o, OfferLine l) =>
        (o.Items.Count == 0 && o.Groups.Count == 0) || o.Items.Contains(l.ItemCode) || (l.GroupCode is not null && o.Groups.Contains(l.GroupCode));

    private static decimal Cents(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>What a line saves by itself.</summary>
    private static decimal OwnSaving(OfferRule o, OfferLine l)
    {
        if (IsSet(o) || !IsFor(o, l) || l.Quantity < (o.Quantity ?? 0))
        {
            return 0;
        }

        return o.Kind == OfferKind.PercentOff ? Cents(Cents(l.Quantity * l.UnitPrice) * o.Value / 100)
            : l.IsPack ? 0
            : Cents(l.Quantity * Math.Min(o.Value, l.UnitPrice));
    }

    /// <summary>The lines with units in a set, and the part of the saving each gets by the value of those units.</summary>
    private static List<(int Line, decimal Saving)> SetSavings(OfferRule o, IReadOnlyList<OfferLine> lines, bool[] taken)
    {
        var units = new List<(int Line, decimal Price)>();
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            if (!taken[i] && !l.IsPack && IsFor(o, l) && l.Quantity == decimal.Truncate(l.Quantity) && l.Quantity <= MaxUnits)
            {
                units.AddRange(Enumerable.Repeat((i, l.UnitPrice), (int)l.Quantity));
            }
        }

        units = [.. units.OrderByDescending(u => u.Price)]; // equal prices stay in the order of the lines
        var size = (o.Quantity ?? 1) + (o.Kind == OfferKind.BuyGet ? o.FreeQuantity ?? 1 : 0);
        var values = new SortedDictionary<int, decimal>();
        var saved = 0m;
        for (var start = 0; start + size <= units.Count; start += size)
        {
            var set = units.GetRange(start, size);
            var saving = o.Kind == OfferKind.SetPrice
                ? set.Sum(u => u.Price) - o.Value
                : set.Skip(o.Quantity ?? 1).Sum(u => Cents(u.Price * o.Value / 100));
            if (saving <= 0)
            {
                break; // the next ones are cheaper still
            }

            saved += saving;
            foreach (var (line, price) in set)
            {
                values[line] = values.GetValueOrDefault(line) + price;
            }
        }

        var total = values.Values.Sum();
        var (before, given) = (0m, 0m);
        var shares = new List<(int, decimal)>();
        foreach (var (line, value) in values)
        {
            before += value;
            var until = Cents(saved * before / total); // of all lines so far: the parts add up to the cent
            shares.Add((line, until - given));
            given = until;
        }

        return shares;
    }
}
