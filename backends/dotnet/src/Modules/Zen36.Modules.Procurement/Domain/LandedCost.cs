using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Domain;

/// <summary>What the costs are shared by.</summary>
public enum CostBasis
{
    Value,
    Quantity,
    Weight,
}

/// <param name="Amount">Base currency, net of recoverable tax.</param>
/// <param name="ItemCode">Only for this item, such as its import duty; null: shared over all.</param>
public sealed record CostInput(string Description, decimal Amount, CostBasis Basis, string? ItemCode);

/// <summary>One item of the receipts, less what went back.</summary>
/// <param name="Value">At the price of the supplier, in the base currency.</param>
/// <param name="UnitWeight">In kg; null: not known.</param>
public sealed record LandedGoods(string ItemCode, string Description, decimal Quantity, decimal Value, decimal? UnitWeight);

/// <summary>
/// Freight, duty, clearing and other costs of goods received earlier, shared over them (approval per policy "proc.landed_cost"). When approved,
/// Inventory makes the goods dearer: what is gone already is a cost at once. The bills of the carrier or agent are entered in payables against the
/// same account this credits.
/// </summary>
public sealed class LandedCost : ApprovableEntity
{
    public const string RecordType = "proc.landed_cost";

    public const int PostingErrorMaxLength = 500;

    public const int MaxReceipts = 20;

    public const int MaxCosts = 50;

    private readonly List<LandedCostReceipt> _receipts = [];
    private readonly List<LandedCostLine> _costs = [];
    private readonly List<LandedCostItem> _items = [];

    private LandedCost() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    /// <summary>Such as the bill of lading or customs entry.</summary>
    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    public string WarehouseCode { get; private set; } = string.Empty;

    public decimal Total { get; private set; }

    /// <summary>What the stock became dearer by; the rest was for goods that are gone. Set when posted.</summary>
    public decimal? InStock { get; private set; }

    /// <summary>Inventory document (SV-...).</summary>
    public string? StockDocumentNumber { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    public IReadOnlyList<LandedCostReceipt> Receipts => _receipts;

    public IReadOnlyList<LandedCostLine> Costs => _costs;

    public IReadOnlyList<LandedCostItem> Items => _items;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public string SourceKey => $"proc:lc:{Id:N}";

    /// <param name="goods">What <see cref="Goods"/> made of the receipts.</param>
    public static Result<LandedCost> Create(
        string number, DateOnly date, string? reference, string? notes, IReadOnlyList<GoodsReceipt> receipts, IReadOnlyList<LandedGoods> goods,
        IReadOnlyList<CostInput> costs, int decimals)
    {
        if (reference?.Trim().Length > 50 || notes?.Trim().Length > 500)
        {
            return ProcErrors.ReferenceTooLong;
        }

        if (receipts.Any(r => r.Date > date))
        {
            return ProcErrors.LandedCostTooEarly;
        }

        var shares = Share(goods, costs, decimals);
        if (shares.IsFailure)
        {
            return shares.Error;
        }

        var landed = new LandedCost
        {
            Number = number,
            Date = date,
            Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            WarehouseCode = receipts[0].WarehouseCode!,
            Total = costs.Sum(c => c.Amount),
        };
        landed._receipts.AddRange(receipts.Select(r => new LandedCostReceipt(landed.Id, r)));
        landed._costs.AddRange(costs.Select((c, i) => new LandedCostLine(landed.Id, i + 1, c)));
        landed._items.AddRange(goods.Select((g, i) => new LandedCostItem(landed.Id, g, shares.Value[i])));
        return landed;
    }

    /// <summary>The stock items of these receipts by code, less what went back.</summary>
    /// <param name="returns">Posted returns, of these receipts and maybe others.</param>
    /// <param name="weights">Of one unit by item code, where known.</param>
    public static Result<IReadOnlyList<LandedGoods>> Goods(
        IReadOnlyList<GoodsReceipt> receipts, IReadOnlyList<PurchaseReturn> returns, IReadOnlyDictionary<string, decimal?> weights, int decimals)
    {
        if (receipts.Count is 0 or > MaxReceipts || receipts.Select(r => r.Id).Distinct().Count() != receipts.Count)
        {
            return ProcErrors.LandedCostReceiptsInvalid;
        }

        if (receipts.FirstOrDefault(r => !r.IsPosted || !r.HasStock) is { } bad)
        {
            return ProcErrors.NothingInStockOf(bad.Number);
        }

        if (receipts.Select(r => r.WarehouseCode).Distinct().Count() > 1)
        {
            return ProcErrors.LandedCostOneWarehouse;
        }

        // The costs of one shipment stay on its own file.
        if (receipts.Select(r => r.ShipmentId).Distinct().Count() > 1)
        {
            return ProcErrors.LandedCostOneShipment;
        }

        var goods = StockOf(receipts, returns, weights, decimals);
        return goods.Count == 0 ? ProcErrors.NothingInStockOf(receipts[0].Number) : Result<IReadOnlyList<LandedGoods>>.Success(goods);
    }

    /// <summary>By item code, less what went back.</summary>
    public static IReadOnlyList<LandedGoods> StockOf(
        IReadOnlyList<GoodsReceipt> receipts, IReadOnlyList<PurchaseReturn> returns, IReadOnlyDictionary<string, decimal?> weights, int decimals)
    {
        var back = returns.Where(r => r.IsPosted).SelectMany(r => r.Lines.Select(l => (r.ReceiptId, l.OrderLineNo, l.Quantity))).ToLookup(l => (l.ReceiptId, l.OrderLineNo), l => l.Quantity);
        return receipts
            .SelectMany(r => r.Lines.Where(l => l.ItemCode is not null).Select(l => (Line: l, UnitCost: r.UnitCost(l), Quantity: l.Quantity - back[(r.Id, l.OrderLineNo)].Sum())))
            .Where(l => l.Quantity > 0)
            .GroupBy(l => l.Line.ItemCode!)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new LandedGoods(
                g.Key, g.First().Line.Description, g.Sum(l => l.Quantity), Round(g.Sum(l => l.Quantity * l.UnitCost), decimals), weights.GetValueOrDefault(g.Key)))
            .ToList();
    }

    /// <summary>What each of the goods bears of the costs, in the same order. Every cost is shared to the last cent.</summary>
    public static Result<IReadOnlyList<decimal>> Share(IReadOnlyList<LandedGoods> goods, IReadOnlyList<CostInput> costs, int decimals)
    {
        if (costs.Count is 0 or > MaxCosts)
        {
            return ProcErrors.CostsRequired;
        }

        var shares = new decimal[goods.Count];
        for (var c = 0; c < costs.Count; c++)
        {
            var cost = costs[c];
            if (!IsCost(cost.Description, cost.Amount, cost.Basis, decimals))
            {
                return ProcErrors.CostInvalid(c + 1);
            }

            var only = string.IsNullOrWhiteSpace(cost.ItemCode) ? null : cost.ItemCode.Trim().ToUpperInvariant();
            var bearing = Enumerable.Range(0, goods.Count).Where(i => only is null || goods[i].ItemCode == only).ToList();
            if (bearing.Count == 0)
            {
                return ProcErrors.CostItemNotReceived(c + 1, only!);
            }

            if (cost.Basis == CostBasis.Weight && bearing.FirstOrDefault(i => goods[i].UnitWeight is null, -1) is >= 0 and var light)
            {
                return ProcErrors.WeightMissing(goods[light].ItemCode);
            }

            var measures = bearing.Select(i => cost.Basis switch
            {
                CostBasis.Value => goods[i].Value,
                CostBasis.Quantity => goods[i].Quantity,
                _ => goods[i].Quantity * goods[i].UnitWeight!.Value,
            }).ToList();
            var all = measures.Sum();
            if (all == 0)
            {
                return ProcErrors.NoValueToShareBy(c + 1);
            }

            // Rounded on the running total, so the shares add up to the cost.
            var (soFar, given) = (0m, 0m);
            for (var i = 0; i < bearing.Count; i++)
            {
                soFar += measures[i];
                var upTo = Round(cost.Amount * soFar / all, decimals);
                shares[bearing[i]] += upTo - given;
                given = upTo;
            }
        }

        return shares;
    }

    internal static bool IsCost(string? description, decimal amount, CostBasis basis, int decimals) =>
        !string.IsNullOrWhiteSpace(description) && description.Trim().Length <= 200 && amount is > 0 and <= 1_000_000_000_000m
        && decimal.Round(amount, decimals) == amount && Enum.IsDefined(basis);

    public void MarkPosted(string stockDocumentNumber, decimal inStock, DateTimeOffset now)
    {
        StockDocumentNumber = stockDocumentNumber;
        InStock = inStock;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;

    private static decimal Round(decimal amount, int decimals) => decimal.Round(amount, decimals, MidpointRounding.AwayFromZero);
}

public sealed class LandedCostReceipt : Entity
{
    private LandedCostReceipt() { } // EF Core

    internal LandedCostReceipt(Guid landedCostId, GoodsReceipt receipt) =>
        (LandedCostId, ReceiptId, ReceiptNumber, OrderNumber) = (landedCostId, receipt.Id, receipt.Number, receipt.OrderNumber);

    public Guid LandedCostId { get; private set; }

    public Guid ReceiptId { get; private set; }

    public string ReceiptNumber { get; private set; } = string.Empty;

    public string OrderNumber { get; private set; } = string.Empty;
}

public sealed class LandedCostLine : Entity
{
    private LandedCostLine() { } // EF Core

    internal LandedCostLine(Guid landedCostId, int lineNo, CostInput cost)
    {
        LandedCostId = landedCostId;
        LineNo = lineNo;
        Description = cost.Description.Trim();
        Amount = cost.Amount;
        Basis = cost.Basis;
        ItemCode = string.IsNullOrWhiteSpace(cost.ItemCode) ? null : cost.ItemCode.Trim().ToUpperInvariant();
    }

    public Guid LandedCostId { get; private set; }

    public int LineNo { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public CostBasis Basis { get; private set; }

    public string? ItemCode { get; private set; }
}

public sealed class LandedCostItem : Entity
{
    private LandedCostItem() { } // EF Core

    internal LandedCostItem(Guid landedCostId, LandedGoods goods, decimal share)
    {
        LandedCostId = landedCostId;
        ItemCode = goods.ItemCode;
        Description = goods.Description;
        Quantity = goods.Quantity;
        Value = goods.Value;
        UnitWeight = goods.UnitWeight;
        Share = share;
    }

    public Guid LandedCostId { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal Value { get; private set; }

    public decimal? UnitWeight { get; private set; }

    public decimal Share { get; private set; }

    public LandedGoods ToGoods() => new(ItemCode, Description, Quantity, Value, UnitWeight);
}
