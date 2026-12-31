using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Domain;

/// <summary>
/// Works out what posting a stock document does (stock changes, line values, journal) without changing anything,
/// so nothing moves unless the ledger accepts the journal. Weighted average cost per item per warehouse.
/// </summary>
public sealed class StockPlan
{
    private readonly List<Change> _changes = [];
    private readonly Dictionary<Guid, (decimal QuantityChange, decimal Value)> _lines = [];
    private readonly Dictionary<string, decimal> _accounts = new(StringComparer.Ordinal);

    private StockPlan(StockDocument document) => Document = document;

    public StockDocument Document { get; }

    public decimal TotalValue => _lines.Values.Sum(l => l.Value);

    /// <summary>Net per account: positive is a debit, negative a credit; accounts that net to zero are left out.</summary>
    public IReadOnlyList<(string Account, decimal Debit, decimal Credit)> JournalLines =>
        _accounts.Where(a => a.Value != 0).OrderBy(a => a.Value < 0).ThenBy(a => a.Key, StringComparer.Ordinal)
            .Select(a => (a.Key, a.Value > 0 ? a.Value : 0m, a.Value < 0 ? -a.Value : 0m)).ToList();

    public static Result<StockPlan> Create(
        StockDocument document, IReadOnlyDictionary<Guid, Item> items, IReadOnlyDictionary<(Guid Item, Guid Warehouse), StockBalance> balances, int decimals,
        IReadOnlyList<OnTheWay>? onTheWay = null)
    {
        var plan = new StockPlan(document);
        foreach (var line in document.Lines)
        {
            if (!items.TryGetValue(line.ItemId, out var item))
            {
                return InvErrors.ItemIdNotFound(line.ItemId);
            }

            var balance = balances.GetValueOrDefault((item.Id, document.WarehouseId));
            var onHand = balance?.Quantity ?? 0m;
            var held = balance?.Value ?? 0m;
            if (document.Kind != StockDocumentKind.CostChange && balance?.LastMoveDate is { } last && last > document.Date)
            {
                return InvErrors.BackDated(item.Code, document.WarehouseCode, last);
            }

            switch (document.Kind)
            {
                case StockDocumentKind.Receipt:
                {
                    var value = Round(line.Quantity * line.UnitCost!.Value, decimals);
                    plan.Add(line, item, document.WarehouseId, line.Quantity, value);
                    plan.Post(item.InventoryAccountCode, value);
                    plan.Post(document.ContraAccountCode!, -value);
                    break;
                }

                case StockDocumentKind.Issue:
                {
                    var value = OutValue(item, document.WarehouseCode, onHand, held, line.Quantity, decimals);
                    if (value.IsFailure)
                    {
                        return value.Error;
                    }

                    plan.Add(line, item, document.WarehouseId, -line.Quantity, value.Value);
                    // Sent back to a supplier: they owe what they charged; what average cost differs from it is a gain or loss on the item.
                    var charged = line.UnitCost is { } price ? Round(line.Quantity * price, decimals) : value.Value;
                    plan.Post(document.ContraAccountCode!, charged);
                    plan.Post(item.AdjustmentAccountCode, value.Value - charged);
                    plan.Post(item.InventoryAccountCode, -value.Value);
                    break;
                }

                case StockDocumentKind.Transfer:
                {
                    var target = balances.GetValueOrDefault((item.Id, document.ToWarehouseId!.Value));
                    if (!document.Travels && target?.LastMoveDate is { } targetLast && targetLast > document.Date)
                    {
                        return InvErrors.BackDated(item.Code, document.ToWarehouseCode!, targetLast);
                    }

                    var value = OutValue(item, document.WarehouseCode, onHand, held, line.Quantity, decimals);
                    if (value.IsFailure)
                    {
                        return value.Error;
                    }

                    plan.Add(line, item, document.WarehouseId, -line.Quantity, value.Value);
                    plan._changes.Add(new Change(item.Id, document.TransferTargetId!.Value, line.Quantity, value.Value));
                    break;
                }

                case StockDocumentKind.Count:
                {
                    var difference = line.Quantity - onHand;
                    if (difference > 0)
                    {
                        decimal? cost = line.UnitCost ?? (onHand > 0 ? held / onHand : null);
                        if (cost is null)
                        {
                            return InvErrors.CountCostUnknown(item.Code, document.WarehouseCode);
                        }

                        var value = Round(difference * cost.Value, decimals);
                        plan.Add(line, item, document.WarehouseId, difference, value);
                        plan.Post(item.InventoryAccountCode, value);
                        plan.Post(item.AdjustmentAccountCode, -value);
                    }
                    else if (difference < 0)
                    {
                        var value = OutValue(item, document.WarehouseCode, onHand, held, -difference, decimals).Value;
                        plan.Add(line, item, document.WarehouseId, difference, value);
                        plan.Post(item.AdjustmentAccountCode, value);
                        plan.Post(item.InventoryAccountCode, -value);
                    }
                    else
                    {
                        plan._lines[line.Id] = (0m, 0m);
                    }

                    break;
                }

                case StockDocumentKind.Arrival:
                {
                    var left = onTheWay?.FirstOrDefault(l => l.ItemId == item.Id);
                    var gone = line.Quantity + line.Missing;
                    if (left is null || gone > left.Quantity) // another arrival was posted since
                    {
                        return InvErrors.ArrivalTooMuch(item.Code, left?.Quantity ?? 0);
                    }

                    var value = Share(left.Value, gone, left.Quantity, decimals);
                    var lost = Share(value, line.Missing, gone, decimals);
                    plan._lines[line.Id] = (line.Quantity, value);
                    plan._changes.Add(new Change(item.Id, document.TransitWarehouseId!.Value, -gone, value));
                    if (line.Quantity > 0)
                    {
                        plan._changes.Add(new Change(item.Id, document.WarehouseId, line.Quantity, value - lost));
                    }

                    plan.Post(item.AdjustmentAccountCode, lost);
                    plan.Post(item.InventoryAccountCode, -lost);
                    break;
                }

                case StockDocumentKind.CostChange:
                {
                    // May be dated before the last movement: no quantity moves, and the bills of a shipment come late.
                    var cost = line.AddedCost!.Value;
                    var value = onHand >= line.Quantity ? cost : Round(cost * onHand / line.Quantity, decimals);
                    plan._lines[line.Id] = (0m, value);
                    if (value != 0)
                    {
                        plan._changes.Add(new Change(item.Id, document.WarehouseId, 0m, value));
                    }

                    plan.Post(item.InventoryAccountCode, value);
                    plan.Post(document.SoldAccountCode ?? item.AdjustmentAccountCode, cost - value);
                    plan.Post(document.ContraAccountCode!, -cost);
                    break;
                }
            }
        }

        return plan;
    }

    /// <summary>Moves the stock, writes the stock card and marks the document posted. Call only after the ledger accepted.</summary>
    public void Apply(
        IDictionary<(Guid Item, Guid Warehouse), StockBalance> balances, Action<StockBalance> addBalance, Action<StockMove> addMove,
        Guid? journalId, DateTimeOffset now)
    {
        foreach (var change in _changes)
        {
            if (!balances.TryGetValue((change.ItemId, change.WarehouseId), out var balance))
            {
                balance = new StockBalance(change.ItemId, change.WarehouseId);
                balances[(change.ItemId, change.WarehouseId)] = balance;
                addBalance(balance);
            }

            var signedValue = change.Quantity < 0 ? -change.Value : change.Value;
            balance.Apply(Document.Date, change.Quantity, signedValue);
            addMove(new StockMove(Document, change.ItemId, change.WarehouseId, change.Quantity, signedValue, balance));
        }

        foreach (var line in Document.Lines)
        {
            var (quantityChange, value) = _lines[line.Id];
            line.SetPosted(quantityChange, value);
        }

        Document.MarkPosted(journalId, TotalValue, now);
    }

    private static Result<decimal> OutValue(Item item, string warehouse, decimal onHand, decimal held, decimal quantity, int decimals)
    {
        if (quantity > onHand)
        {
            return InvErrors.InsufficientStock(item.Code, warehouse, onHand, quantity);
        }

        return Share(held, quantity, onHand, decimals);
    }

    /// <summary>Taking everything takes all the value, so no rounding crumbs are left behind.</summary>
    private static decimal Share(decimal value, decimal part, decimal whole, int decimals) => part == whole ? value : Math.Min(value, Round(value * part / whole, decimals));

    private static decimal Round(decimal amount, int decimals) => decimal.Round(amount, decimals, MidpointRounding.AwayFromZero);

    private void Add(StockDocumentLine line, Item item, Guid warehouseId, decimal quantity, decimal value)
    {
        _changes.Add(new Change(item.Id, warehouseId, quantity, value));
        _lines[line.Id] = (quantity, value);
    }

    private void Post(string account, decimal amount) => _accounts[account] = _accounts.GetValueOrDefault(account) + amount;

    private sealed record Change(Guid ItemId, Guid WarehouseId, decimal Quantity, decimal Value);
}
