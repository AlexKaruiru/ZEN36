using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Application.Dtos;

public sealed record ShipmentPaperDto(string Kind, string? Number, DateOnly? ReceivedOn);

public sealed record ShipmentCostDto(string Description, decimal Amount, CostBasis Basis);

/// <param name="Costs">What is expected before the bills are in: base currency, net of recoverable tax.</param>
/// <param name="Revision">Of the file as the user saw it; refused when somebody changed it since. Null: not checked.</param>
public sealed record SaveShipmentRequest(
    IReadOnlyList<Guid> OrderIds, TransportMode Mode, string? Carrier, string? TransportNumber, string? Containers, string? Port, string? Agent, string? DeclarationNumber,
    string? EntryNumber, string? Notes, DateOnly? DepartedOn, DateOnly? ExpectedOn, DateOnly? ArrivedOn, DateOnly? FreeUntil, DateOnly? ClearedOn,
    IReadOnlyList<ShipmentPaperDto>? Papers, IReadOnlyList<ShipmentCostDto>? Costs, int? Revision = null);

public sealed record ShipmentOrderDto(Guid OrderId, string OrderNumber, string SupplierName);

public sealed record ShipmentReceiptDto(Guid ReceiptId, string ReceiptNumber, string OrderNumber, DateOnly Date, ApprovalStatus Status, bool Posted);

public sealed record ShipmentLandedCostDto(Guid LandedCostId, string Number, DateOnly Date, decimal Total, ApprovalStatus Status, bool Posted);

public sealed record ShipmentSummaryDto(
    Guid Id, string Number, ShipmentState State, bool Late, TransportMode Mode, string? Carrier, string? TransportNumber, string? Port, DateOnly? ExpectedOn, DateOnly? ArrivedOn,
    DateOnly? FreeUntil, int PapersMissing, IReadOnlyList<ShipmentOrderDto> Orders);

/// <param name="ExpectedCosts">Total of <paramref name="Costs"/>.</param>
/// <param name="ActualCosts">Of the posted landed costs of its receipts.</param>
/// <param name="Items">What came in, less what went back, and what it really cost.</param>
public sealed record ShipmentDto(
    Guid Id, string Number, ShipmentState State, bool Late, TransportMode Mode, string? Carrier, string? TransportNumber, string? Containers, string? Port, string? Agent,
    string? DeclarationNumber, string? EntryNumber, string? Notes, DateOnly? DepartedOn, DateOnly? ExpectedOn, DateOnly? ArrivedOn, DateOnly? FreeUntil, DateOnly? ClearedOn,
    DateTimeOffset? ClosedAt, string? ClosedBy, string CreatedBy, DateTimeOffset CreatedAt, string ChangedBy, DateTimeOffset ChangedAt, int Revision,
    decimal ExpectedCosts, decimal ActualCosts,
    IReadOnlyList<ShipmentOrderDto> Orders, IReadOnlyList<ShipmentPaperDto> Papers, IReadOnlyList<ShipmentCostDto> Costs,
    IReadOnlyList<ShipmentReceiptDto> Receipts, IReadOnlyList<ShipmentLandedCostDto> LandedCosts, IReadOnlyList<LandedCostItemDto> Items);

internal static class ShipmentMappings
{
    public static ShipmentSummaryDto ToSummary(this Shipment s, DateOnly today) => new(
        s.Id, s.Number, s.State, s.IsLate(today), s.Mode, s.Carrier, s.TransportNumber, s.Port, s.ExpectedOn, s.ArrivedOn, s.FreeUntil, s.Papers.Count(p => p.ReceivedOn is null), OrdersOf(s));

    public static ShipmentDto ToDto(this Shipment s, IReadOnlyList<GoodsReceipt> receipts, IReadOnlyList<LandedCost> landed, IReadOnlyList<LandedGoods> goods, DateOnly today) => new(
        s.Id, s.Number, s.State, s.IsLate(today), s.Mode, s.Carrier, s.TransportNumber, s.Containers, s.Port, s.Agent, s.DeclarationNumber, s.EntryNumber, s.Notes,
        s.DepartedOn, s.ExpectedOn, s.ArrivedOn, s.FreeUntil, s.ClearedOn, s.ClosedAt, s.ClosedBy, s.CreatedBy, s.CreatedAt, s.LastChangedBy, s.ModifiedAt ?? s.CreatedAt, s.Revision,
        s.Costs.Sum(c => c.Amount), landed.Where(c => c.IsPosted).Sum(c => c.Total),
        OrdersOf(s),
        [.. s.Papers.OrderBy(p => p.LineNo).Select(p => new ShipmentPaperDto(p.Kind, p.Number, p.ReceivedOn))],
        [.. s.Costs.OrderBy(c => c.LineNo).Select(c => new ShipmentCostDto(c.Description, c.Amount, c.Basis))],
        [.. receipts.Select(r => new ShipmentReceiptDto(r.Id, r.Number, r.OrderNumber, r.Date, r.Status, r.IsPosted))],
        [.. landed.Select(c => new ShipmentLandedCostDto(c.Id, c.Number, c.Date, c.Total, c.Status, c.IsPosted))],
        ItemsOf(goods, landed));

    private static List<ShipmentOrderDto> OrdersOf(Shipment s) =>
        [.. s.Orders.OrderBy(o => o.OrderNumber, StringComparer.Ordinal).Select(o => new ShipmentOrderDto(o.OrderId, o.OrderNumber, o.SupplierName))];

    private static List<LandedCostItemDto> ItemsOf(IReadOnlyList<LandedGoods> goods, IReadOnlyList<LandedCost> landed)
    {
        var shares = landed.Where(c => c.IsPosted).SelectMany(c => c.Items).ToLookup(i => i.ItemCode, i => i.Share);
        return [.. goods.Select(g => (Goods: g, Share: shares[g.ItemCode].Sum())).Select(g => new LandedCostItemDto(
            g.Goods.ItemCode, g.Goods.Description, g.Goods.Quantity, g.Goods.Value, g.Goods.Quantity * g.Goods.UnitWeight, g.Share,
            ProcMappings.PerUnit(g.Goods.Value, g.Goods.Quantity), ProcMappings.PerUnit(g.Goods.Value + g.Share, g.Goods.Quantity)))];
    }
}
