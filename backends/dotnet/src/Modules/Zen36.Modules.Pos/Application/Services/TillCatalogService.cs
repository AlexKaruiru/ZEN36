using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Application.Services;

/// <summary>What a till can sell, for cashiers who may see neither Inventory nor the ledger.</summary>
// Not yet: price lists of Sales. An item without a price of its own is offered at the price it last sold for.
public sealed class TillCatalogService(IPosRepository store, IStockOnHand stock, IItemSelling selling, IOffers offers, ITaxCodeList taxCodes, IClock clock) : ITillCatalogService
{
    private static readonly TimeSpan PriceMemory = TimeSpan.FromDays(90);

    public async Task<Result<TillCatalogDto>> GetAsync(string tillCode, CancellationToken cancellationToken)
    {
        var code = tillCode.Trim().ToUpperInvariant();
        if (await store.GetTillAsync(code, cancellationToken) is not { } till)
        {
            return PosErrors.TillNotFound(code);
        }

        var usable = await taxCodes.ListUsableAsync(cancellationToken);
        var sold = await store.SoldNotIssuedAsync(till.WarehouseCode, cancellationToken);
        var prices = (await store.LastPricesAsync(clock.UtcNow - PriceMemory, cancellationToken)).ToDictionary(p => p.ItemCode);
        var how = (await selling.ListAsync(null, cancellationToken)).ToDictionary(s => s.ItemCode);
        var items = (await stock.ListAsync(till.WarehouseCode, cancellationToken)).Select(i =>
        {
            var last = prices.GetValueOrDefault(i.ItemCode);
            var tax = usable.Any(t => t.Code == last?.TaxCode) ? last?.TaxCode : null;
            return new TillItemDto(i.ItemCode, i.ItemName, i.Unit, i.Quantity - sold.GetValueOrDefault(i.ItemCode), last?.UnitPrice, tax,
                how[i.ItemCode].GroupCode, how[i.ItemCode].GroupName, how[i.ItemCode].Price, how[i.ItemCode].TaxCode, how[i.ItemCode].Barcodes,
                how[i.ItemCode].Packs.Select(p => new TillPackDto(p.Name, p.Quantity, p.Price, p.Barcodes)).ToList());
        });
        var now = BusinessTime.Local(clock.UtcNow);
        var today = (await offers.OnAsync(DateOnly.FromDateTime(now.DateTime), cancellationToken)).OrderBy(o => o.Rule.Code, StringComparer.Ordinal).Select(o => new TillOfferDto(
            o.Rule.Code, o.Rule.Name, o.Rule.Kind.ToString(), o.Rule.Value, o.Rule.Quantity, o.Rule.FreeQuantity, o.Rule.Items.ToList(), o.Rule.Groups.ToList(), o.From, o.To));
        return new TillCatalogDto(
            items.ToList(), usable.Select(t => new TillTaxCodeDto(t.Code, t.Name, t.Rate)).ToList(), today.ToList(), (int)now.Offset.TotalMinutes);
    }
}
