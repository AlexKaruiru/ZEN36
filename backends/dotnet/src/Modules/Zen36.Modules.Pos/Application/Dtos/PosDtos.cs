using Zen36.Modules.Pos.Domain;

namespace Zen36.Modules.Pos.Application.Dtos;

public sealed record CreatePaymentMethodRequest(string Code, string Name, PaymentKind Kind, string? AccountCode);

public sealed record PaymentMethodDto(string Code, string Name, PaymentKind Kind, string? AccountCode, bool IsActive);

public sealed record CreateTillRequest(string Code, string Name, string WarehouseCode, string CashAccountCode);

public sealed record TillDto(Guid Id, string Code, string Name, string WarehouseCode, string CashAccountCode, bool IsActive, Guid? OpenShiftId);

public sealed record SetActiveRequest(bool IsActive);

public sealed record OpenShiftRequest(string TillCode, string Cashier, decimal OpeningFloat);

public sealed record CloseShiftRequest(decimal CountedCash, string? Note);

public sealed record PaymentTotalDto(string MethodCode, PaymentKind Kind, decimal Amount);

/// <summary>
/// Running (X) totals while open; the final (Z) figures once closed. Voided sales are counted apart. GrossSales, TaxTotal and
/// CashTaken are null, and Payments empty, while the shift is open for a caller who may not see every shift: the drawer is counted blind.
/// </summary>
public sealed record ShiftDto(
    Guid Id, string Number, string TillCode, string Cashier, ShiftStatus Status, DateTimeOffset OpenedAt, DateTimeOffset? EndedAt, DateTimeOffset? ClosedAt, decimal OpeningFloat, decimal CashIn, decimal CashOut,
    int SalesCount, int VoidedCount, decimal? GrossSales, decimal? TaxTotal, decimal? CashTaken, IReadOnlyList<PaymentTotalDto> Payments,
    decimal? ExpectedCash, decimal? CountedCash, decimal? Variance, string? CloseNote, bool Posted, long? JournalNumber, string? StockIssueNumber, string? PostingError);

public sealed record SaleLineRequest(string ItemCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode, string? Pack = null);

public sealed record SalePaymentRequest(string MethodCode, decimal Amount, string? Reference);

/// <param name="ClientReference">The till's own unique id for this sale; sending it again returns the first sale (offline sync).</param>
/// <param name="SoldAt">When the till sold it (offline); default now.</param>
public sealed record CreateSaleRequest(
    Guid ShiftId, string ClientReference, DateTimeOffset? SoldAt, string? CustomerName, IReadOnlyList<SaleLineRequest> Lines, IReadOnlyList<SalePaymentRequest> Payments);

public sealed record VoidSaleRequest(string Reason);

/// <param name="Limit">The most at one time; null: any amount.</param>
public sealed record CreateCashReasonRequest(string Code, string Name, CashDirection Direction, string AccountCode, decimal? Limit);

public sealed record CashReasonDto(string Code, string Name, CashDirection Direction, string AccountCode, decimal? Limit, bool IsActive);

/// <param name="ClientReference">The till's own id; sending it again records nothing twice.</param>
public sealed record RecordCashRequest(string ClientReference, string ReasonCode, decimal Amount, string? Note);

public sealed record CashMovementDto(Guid Id, string ReasonCode, string Reason, CashDirection Direction, decimal Amount, string? Note, string? VoidReason, DateTimeOffset At, string By);

/// <param name="PriceChanged">The cashier chose this price or tax over the item's fixed one.</param>
public sealed record HeldLine(string ItemCode, string? Pack, decimal Quantity, decimal UnitPrice, string? TaxCode, bool PriceChanged);

/// <param name="ClientReference">The till's own id of the basket; sending it again holds nothing twice.</param>
public sealed record HoldSaleRequest(string ClientReference, string? Note, IReadOnlyList<HeldLine> Lines);

public sealed record HeldSaleDto(Guid Id, string TillCode, string? Note, HeldSaleStatus Status, DateTimeOffset HeldAt, string HeldBy, IReadOnlyList<HeldLine> Lines);

public sealed record SaleLineDto(int LineNo, string ItemCode, string Description, decimal Quantity, decimal UnitPrice, decimal Gross, decimal Net, decimal Tax, string? TaxCode,
    string? Pack, decimal PackSize, decimal? ListPrice, decimal Discount, string? OfferCode, string? OfferName);

public sealed record SalePaymentDto(string MethodCode, PaymentKind Kind, decimal Amount, string? Reference);

public sealed record SaleDto(
    Guid Id, string Number, Guid ShiftId, string ClientReference, DateTimeOffset SoldAt, string? CustomerName, decimal Total, decimal Change, SaleStatus Status,
    string? VoidReason, string CreatedBy, IReadOnlyList<SaleLineDto> Lines, IReadOnlyList<SalePaymentDto> Payments);

/// <param name="Quantity">On hand in the till's warehouse, less what tills sold and have not issued yet.</param>
/// <param name="Price">Fixed price of one unit, tax included; TaxCode goes with it.</param>
/// <param name="LastPrice">Tax-inclusive price of the latest sale; null when not sold recently.</param>
public sealed record TillItemDto(string Code, string Name, string Unit, decimal Quantity, decimal? LastPrice, string? LastTaxCode,
    string? GroupCode, string? Group, decimal? Price, string? TaxCode, IReadOnlyList<string> Barcodes, IReadOnlyList<TillPackDto> Packs);

/// <param name="Quantity">Units in one pack.</param>
public sealed record TillPackDto(string Name, decimal Quantity, decimal? Price, IReadOnlyList<string> Barcodes);

public sealed record TillTaxCodeDto(string Code, string Name, decimal Rate);

/// <summary>An offer of today, as Inventory keeps it: the till works out the basket itself, and the server again when it is sold.</summary>
public sealed record TillOfferDto(
    string Code, string Name, string Kind, decimal Value, int? Quantity, int? FreeQuantity, IReadOnlyList<string> Items, IReadOnlyList<string> Groups, TimeOnly? From, TimeOnly? To);

/// <param name="UtcOffset">Minutes the shop's clock is ahead of UTC: the hours of an offer are the shop's.</param>
public sealed record TillCatalogDto(IReadOnlyList<TillItemDto> Items, IReadOnlyList<TillTaxCodeDto> TaxCodes, IReadOnlyList<TillOfferDto> Offers, int UtcOffset);

internal static class PosMappings
{
    public static PaymentMethodDto ToDto(this PaymentMethod m) => new(m.Code, m.Name, m.Kind, m.AccountCode, m.IsActive);

    public static TillDto ToDto(this Till t, Guid? openShiftId) => new(t.Id, t.Code, t.Name, t.WarehouseCode, t.CashAccountCode, t.IsActive, openShiftId);

    public static SaleDto ToDto(this PosSale s) => new(
        s.Id, s.Number, s.ShiftId, s.ClientReference, s.SoldAt, s.CustomerName, s.Total, s.Change, s.Status, s.VoidReason, s.CreatedBy,
        s.Lines.OrderBy(l => l.LineNo).Select(l => new SaleLineDto(l.LineNo, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.Gross, l.Net, l.Tax, l.TaxCode, l.Pack, l.PackSize, l.ListPrice, l.Discount, l.OfferCode, l.OfferName)).ToList(),
        s.Payments.Select(p => new SalePaymentDto(p.MethodCode, p.Kind, p.Amount, p.Reference)).ToList());

    public static CashReasonDto ToDto(this CashReason r) => new(r.Code, r.Name, r.Direction, r.AccountCode, r.Limit, r.IsActive);

    public static CashMovementDto ToDto(this CashMovement m) => new(m.Id, m.ReasonCode, m.ReasonName, m.Direction, m.Amount, m.Note, m.VoidReason, m.CreatedAt, m.CreatedBy);

    public static HeldSaleDto ToDto(this HeldSale h) => new(
        h.Id, h.TillCode, h.Note, h.Status, h.CreatedAt, h.CreatedBy,
        h.Lines.OrderBy(l => l.LineNo).Select(l => new HeldLine(l.ItemCode, l.Pack, l.Quantity, l.UnitPrice, l.TaxCode, l.PriceChanged)).ToList());

    /// <param name="blind">The caller has yet to count the drawer and is not told what should be in it.</param>
    public static ShiftDto ToDto(this Shift s, IReadOnlyList<PosSale> sales, bool blind = false)
    {
        var done = sales.Where(x => x.Status == SaleStatus.Completed).ToList();
        var payments = done.SelectMany(x => x.Payments).GroupBy(p => (p.MethodCode, p.Kind))
            .Select(g => new PaymentTotalDto(g.Key.MethodCode, g.Key.Kind, g.Sum(p => p.Amount))).OrderBy(p => p.MethodCode).ToList();
        return new ShiftDto(
            s.Id, s.Number, s.TillCode, s.Cashier, s.Status, s.OpenedAt, s.EndedAt, s.ClosedAt, s.OpeningFloat, s.CashIn, s.CashOut, done.Count, sales.Count - done.Count,
            blind ? null : done.Sum(x => x.Total), blind ? null : done.SelectMany(x => x.Lines).Sum(l => l.Tax), blind ? null : done.Sum(x => x.CashTaken),
            blind ? [] : payments, s.ExpectedCash, s.CountedCash, s.Variance, s.CloseNote, s.Posted,
            s.JournalNumber, s.StockIssueNumber, s.PostingError);
    }
}
