using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Domain;

public enum TransportMode
{
    Sea,
    Air,
    Road,
}

/// <summary>How far the goods are, by the dates that were filled in.</summary>
public enum ShipmentState
{
    Preparing,
    OnTheWay,

    /// <summary>At the port, airport or border; not cleared yet.</summary>
    Arrived,

    /// <summary>Released by customs.</summary>
    Cleared,

    /// <summary>Everything is in, with its costs; nothing changes any more.</summary>
    Closed,
}

/// <param name="Kind">Such as "Bill of lading".</param>
/// <param name="ReceivedOn">Null: still to come.</param>
public sealed record ShipmentPaperInput(string Kind, string? Number, DateOnly? ReceivedOn);

/// <summary>What is expected before the bills are in: base currency, net of recoverable tax.</summary>
public sealed record ShipmentCostInput(string Description, decimal Amount, CostBasis Basis);

/// <summary>What is known of a shipment; all of it can be filled in later.</summary>
public sealed record ShipmentInput(
    TransportMode Mode, string? Carrier, string? TransportNumber, string? Containers, string? Port, string? Agent, string? DeclarationNumber, string? EntryNumber, string? Notes,
    DateOnly? DepartedOn, DateOnly? ExpectedOn, DateOnly? ArrivedOn, DateOnly? FreeUntil, DateOnly? ClearedOn,
    IReadOnlyList<ShipmentPaperInput> Papers, IReadOnlyList<ShipmentCostInput> Costs);

/// <summary>
/// The file of goods that come from abroad: which orders, where they are, which papers are in, and what freight, duty and clearing should cost. It books
/// nothing: goods are received (<see cref="GoodsReceipt.ShipmentId"/>) and their costs added (<see cref="LandedCost"/>) as always.
/// </summary>
public sealed class Shipment : AuditableEntity
{
    public const int MaxOrders = 20;

    public const int MaxPapers = 50;

    private readonly List<ShipmentOrder> _orders = [];
    private readonly List<ShipmentPaper> _papers = [];
    private readonly List<ShipmentCost> _costs = [];

    private Shipment() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public TransportMode Mode { get; private set; }

    /// <summary>Shipping line, airline or haulier, with the vessel or flight.</summary>
    public string? Carrier { get; private set; }

    /// <summary>Bill of lading, air waybill or consignment note.</summary>
    public string? TransportNumber { get; private set; }

    public string? Containers { get; private set; }

    /// <summary>Where it arrives.</summary>
    public string? Port { get; private set; }

    /// <summary>The clearing agent.</summary>
    public string? Agent { get; private set; }

    /// <summary>Import declaration (IDF).</summary>
    public string? DeclarationNumber { get; private set; }

    public string? EntryNumber { get; private set; }

    public string? Notes { get; private set; }

    public DateOnly? DepartedOn { get; private set; }

    public DateOnly? ExpectedOn { get; private set; }

    public DateOnly? ArrivedOn { get; private set; }

    /// <summary>The last day without a charge for storage or the container.</summary>
    public DateOnly? FreeUntil { get; private set; }

    public DateOnly? ClearedOn { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosedBy { get; private set; }

    /// <summary>Goes up with every change, so that two people on one file do not undo each other.</summary>
    public int Revision { get; private set; }

    public IReadOnlyList<ShipmentOrder> Orders => _orders;

    public IReadOnlyList<ShipmentPaper> Papers => _papers;

    public IReadOnlyList<ShipmentCost> Costs => _costs;

    public bool IsClosed => ClosedAt is not null;

    public ShipmentState State =>
        IsClosed ? ShipmentState.Closed
        : ClearedOn is not null ? ShipmentState.Cleared
        : ArrivedOn is not null ? ShipmentState.Arrived
        : DepartedOn is not null ? ShipmentState.OnTheWay
        : ShipmentState.Preparing;

    /// <summary>Should have arrived by now, or storage is being charged.</summary>
    public bool IsLate(DateOnly today) => !IsClosed && ClearedOn is null && (ArrivedOn is null ? ExpectedOn < today : FreeUntil < today);

    public static Result<Shipment> Create(string number, ShipmentInput input, IReadOnlyList<PurchaseOrder> orders, int decimals)
    {
        var shipment = new Shipment { Number = number };
        var set = shipment.Change(input, orders, [], decimals);
        return set.IsFailure ? set.Error : shipment;
    }

    /// <param name="received">Orders of which goods were received from this shipment: they stay.</param>
    public Result Change(ShipmentInput input, IReadOnlyList<PurchaseOrder> orders, IReadOnlyCollection<Guid> received, int decimals)
    {
        if (IsClosed)
        {
            return ProcErrors.ShipmentClosed(Number);
        }

        var valid = Check(input, decimals);
        if (valid.IsFailure)
        {
            return valid;
        }

        if (orders.Count is 0 or > MaxOrders || orders.Select(o => o.Id).Distinct().Count() != orders.Count)
        {
            return ProcErrors.ShipmentOrdersInvalid;
        }

        // An order that was closed since stays on the file it was on.
        if (orders.FirstOrDefault(o => !o.IsOpen && _orders.All(x => x.OrderId != o.Id)) is { } notOpen)
        {
            return ProcErrors.OrderNotOpen(notOpen.Number);
        }

        if (_orders.Find(o => received.Contains(o.OrderId) && orders.All(x => x.Id != o.OrderId)) is { } gone)
        {
            return ProcErrors.ShipmentOrderReceived(gone.OrderNumber);
        }

        (Mode, Carrier, TransportNumber, Containers, Port) = (input.Mode, Clean(input.Carrier), Clean(input.TransportNumber), Clean(input.Containers), Clean(input.Port));
        (Agent, DeclarationNumber, EntryNumber, Notes) = (Clean(input.Agent), Clean(input.DeclarationNumber), Clean(input.EntryNumber), Clean(input.Notes));
        (DepartedOn, ExpectedOn, ArrivedOn, FreeUntil, ClearedOn) = (input.DepartedOn, input.ExpectedOn, input.ArrivedOn, input.FreeUntil, input.ClearedOn);

        _orders.RemoveAll(o => orders.All(x => x.Id != o.OrderId));
        _orders.AddRange(orders.Where(o => _orders.All(x => x.OrderId != o.Id)).Select(o => new ShipmentOrder(Id, o)).ToList());
        Fit(_papers, input.Papers.Count, i => new ShipmentPaper(Id, i));
        Fit(_costs, input.Costs.Count, i => new ShipmentCost(Id, i));
        foreach (var paper in _papers)
        {
            paper.Set(input.Papers[paper.LineNo - 1]);
        }

        foreach (var cost in _costs)
        {
            cost.Set(input.Costs[cost.LineNo - 1]);
        }

        Revision++;
        return Result.Success();
    }

    private static Result Check(ShipmentInput i, int decimals)
    {
        if (!Enum.IsDefined(i.Mode)
            || new[] { i.Carrier, i.Port, i.Agent }.Any(t => t?.Trim().Length > 100)
            || new[] { i.TransportNumber, i.DeclarationNumber, i.EntryNumber }.Any(t => t?.Trim().Length > 50)
            || i.Containers?.Trim().Length > 200 || i.Notes?.Trim().Length > 500)
        {
            return ProcErrors.ShipmentTextTooLong;
        }

        if (i.ExpectedOn < i.DepartedOn || i.ArrivedOn < i.DepartedOn || i.ClearedOn < i.DepartedOn || i.FreeUntil < i.ArrivedOn)
        {
            return ProcErrors.ShipmentDatesInvalid;
        }

        if (i.Papers.Count > MaxPapers || i.Papers.Any(p => string.IsNullOrWhiteSpace(p.Kind) || p.Kind.Trim().Length > 100 || p.Number?.Trim().Length > 50))
        {
            return ProcErrors.ShipmentPapersInvalid;
        }

        if (i.Costs.Count > LandedCost.MaxCosts)
        {
            return ProcErrors.CostsRequired;
        }

        for (var c = 0; c < i.Costs.Count; c++)
        {
            if (!LandedCost.IsCost(i.Costs[c].Description, i.Costs[c].Amount, i.Costs[c].Basis, decimals))
            {
                return ProcErrors.CostInvalid(c + 1);
            }
        }

        return Result.Success();
    }

    public Result Close(string user, DateTimeOffset now)
    {
        if (IsClosed)
        {
            return ProcErrors.ShipmentClosed(Number);
        }

        (ClosedAt, ClosedBy) = (now, user);
        Revision++;
        return Result.Success();
    }

    /// <summary>A late bill, or closed by mistake.</summary>
    public Result Reopen()
    {
        if (!IsClosed)
        {
            return ProcErrors.ShipmentNotClosed(Number);
        }

        (ClosedAt, ClosedBy) = (null, null);
        Revision++;
        return Result.Success();
    }

    /// <summary>Whether goods of this order can be received from it.</summary>
    public Result CanReceive(PurchaseOrder order) =>
        IsClosed ? ProcErrors.ShipmentClosed(Number)
        : _orders.Any(o => o.OrderId == order.Id) ? Result.Success()
        : ProcErrors.OrderNotOnShipment(order.Number, Number);

    /// <summary>The rows that stay are changed, not made again.</summary>
    private static void Fit<T>(List<T> rows, int count, Func<int, T> make)
        where T : IShipmentRow
    {
        rows.RemoveAll(r => r.LineNo > count);
        for (var lineNo = rows.Count + 1; lineNo <= count; lineNo++)
        {
            rows.Add(make(lineNo));
        }
    }

    internal static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

internal interface IShipmentRow
{
    int LineNo { get; }
}

public sealed class ShipmentOrder : Entity
{
    private ShipmentOrder() { } // EF Core

    internal ShipmentOrder(Guid shipmentId, PurchaseOrder order) => (ShipmentId, OrderId, OrderNumber, SupplierName) = (shipmentId, order.Id, order.Number, order.SupplierName);

    public Guid ShipmentId { get; private set; }

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public string SupplierName { get; private set; } = string.Empty;
}

public sealed class ShipmentPaper : Entity, IShipmentRow
{
    private ShipmentPaper() { } // EF Core

    internal ShipmentPaper(Guid shipmentId, int lineNo) => (ShipmentId, LineNo) = (shipmentId, lineNo);

    public Guid ShipmentId { get; private set; }

    public int LineNo { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public string? Number { get; private set; }

    public DateOnly? ReceivedOn { get; private set; }

    internal void Set(ShipmentPaperInput p) => (Kind, Number, ReceivedOn) = (p.Kind.Trim(), Shipment.Clean(p.Number), p.ReceivedOn);
}

public sealed class ShipmentCost : Entity, IShipmentRow
{
    private ShipmentCost() { } // EF Core

    internal ShipmentCost(Guid shipmentId, int lineNo) => (ShipmentId, LineNo) = (shipmentId, lineNo);

    public Guid ShipmentId { get; private set; }

    public int LineNo { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public CostBasis Basis { get; private set; }

    internal void Set(ShipmentCostInput c) => (Description, Amount, Basis) = (c.Description.Trim(), c.Amount, c.Basis);
}
