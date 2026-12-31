using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Domain;

/// <param name="Quantity">Came in.</param>
/// <param name="Missing">Will not come any more: lost, broken or never loaded.</param>
/// <param name="Batches">Null: what expires first came in, then what expires first is missing.</param>
public sealed record ArrivalLineSpec(string ItemCode, decimal Quantity, decimal Missing, IReadOnlyList<ArrivalBatch>? Batches = null);

public sealed record ArrivalBatch(string Code, DateOnly? ExpiryDate, decimal Quantity, decimal Missing);

/// <summary>What is left on the way of one item of a transfer, at the value it left with: goods of another transfer never change it.</summary>
public sealed record OnTheWay(Guid ItemId, string ItemCode, decimal Quantity, decimal Value, IReadOnlyList<BatchQuantity> Batches)
{
    /// <param name="arrivals">Those to count.</param>
    public static IReadOnlyList<OnTheWay> Of(StockDocument transfer, IEnumerable<StockDocument> arrivals)
    {
        var came = arrivals.SelectMany(a => a.Lines).ToLookup(l => l.ItemId);
        return transfer.Lines.Select(line =>
        {
            var gone = came[line.ItemId].ToList();
            var batches = line.Batches
                .Select(b => b.ToQuantity() with { Quantity = b.Quantity - gone.SelectMany(g => g.Batches).Where(g => g.Code == b.Code).Sum(g => g.Quantity + g.Missing) })
                .Where(b => b.Quantity > 0).OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal).ToList();
            return new OnTheWay(line.ItemId, line.ItemCode, line.Quantity - gone.Sum(g => g.Quantity + g.Missing), (line.Value ?? 0) - gone.Sum(g => g.Value ?? 0), batches);
        }).ToList();
    }

    /// <summary>The batches of an arrival line: as given, or worked out. Empty for an item without batches.</summary>
    internal Result<IReadOnlyList<ArrivalBatch>> BatchesOf(ArrivalLineSpec line)
    {
        if (line.Batches is not { Count: > 0 } given)
        {
            var came = line.Quantity;
            var missing = line.Missing;
            var worked = new List<ArrivalBatch>();
            foreach (var batch in Batches)
            {
                var quantity = Math.Min(came, batch.Quantity);
                var lost = Math.Min(missing, batch.Quantity - quantity);
                came -= quantity;
                missing -= lost;
                if (quantity + lost > 0)
                {
                    worked.Add(new ArrivalBatch(batch.Code, batch.ExpiryDate, quantity, lost));
                }
            }

            return worked;
        }

        var named = given.Select(b => b with { Code = (b.Code ?? string.Empty).Trim().ToUpperInvariant() }).Where(b => b.Quantity != 0 || b.Missing != 0).ToList();
        if (named.Select(b => b.Code).Distinct().Count() != named.Count || named.Any(b => b.Quantity < 0 || b.Missing < 0)
            || named.Sum(b => b.Quantity) != line.Quantity || named.Sum(b => b.Missing) != line.Missing)
        {
            return InvErrors.ArrivalInvalid;
        }

        var checkedOnes = new List<ArrivalBatch>();
        foreach (var batch in named)
        {
            var from = Batches.FirstOrDefault(b => b.Code == batch.Code);
            if (from is null || batch.Quantity + batch.Missing > from.Quantity)
            {
                return InvErrors.ArrivalTooMuch($"{ItemCode} batch {batch.Code}", from?.Quantity ?? 0);
            }

            checkedOnes.Add(batch with { ExpiryDate = from.ExpiryDate });
        }

        return checkedOnes;
    }
}
