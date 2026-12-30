using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Procurement.Application.Dtos;

namespace Zen36.Modules.Procurement.Application.Services;

/// <summary>What the purchase forms offer, for users who may see neither the ledger nor the inventory.</summary>
public sealed class PurchaseChoicesService(ISupplierList suppliers, IInventoryList inventory, IAccountList accounts, ITaxCodeList taxCodes)
{
    public async Task<PurchaseChoicesDto> GetAsync(CancellationToken ct) => new(
        [.. (await suppliers.ListNamesAsync(ct)).Select(s => new PurchaseSupplierChoiceDto(s.Code, s.Name, s.CurrencyCode, s.IsActive))],
        [.. (await inventory.ListItemsAsync(ct)).Select(i => new PurchaseItemChoiceDto(i.Code, i.Name, i.IsActive, i.TracksBatches))],
        [.. (await inventory.ListWarehousesAsync(ct)).Select(w => new PurchaseChoiceDto(w.Code, w.Name, w.IsActive))],
        [.. (await accounts.ListActiveAsync(ct)).Where(a => a.Type is "Expense" or "Asset").Select(a => new PurchaseChoiceDto(a.Code, a.Name, true))],
        [.. (await taxCodes.ListUsableAsync(ct)).Where(t => t.ForPurchases).Select(t => new PurchaseTaxChoiceDto(t.Code, t.Name, t.Rate))]);
}
