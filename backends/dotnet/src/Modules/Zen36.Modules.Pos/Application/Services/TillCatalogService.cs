using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Application.Services;

/// <summary>What a till can sell, for cashiers who may see neither Inventory nor the ledger.</summary>
// Not yet: price lists. Until then an item is offered at the price it last sold for.
public sealed class TillCatalogService(IPosRepository store, IStockOnHand stock, ITaxCodeList taxCodes, IClock clock) : ITillCatalogService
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
        var items = (await stock.ListAsync(till.WarehouseCode, cancellationToken)).Select(i =>
        {
            var last = prices.GetValueOrDefault(i.ItemCode);
            var tax = usable.Any(t => t.Code == last?.TaxCode) ? last?.TaxCode : null;
            return new TillItemDto(i.ItemCode, i.ItemName, i.Unit, i.Quantity - sold.GetValueOrDefault(i.ItemCode), last?.UnitPrice, tax);
        });
        return new TillCatalogDto(items.ToList(), usable.Select(t => new TillTaxCodeDto(t.Code, t.Name, t.Rate)).ToList());
    }
}
