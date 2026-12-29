using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>What the sales forms offer, for users who may see neither the ledger nor the inventory.</summary>
public sealed class SalesChoicesService(ICustomerList customers, IInventoryList inventory, IAccountList accounts, ITaxCodeList taxCodes, IBaseCurrency baseCurrency)
{
    public async Task<SalesChoicesDto> GetAsync(CancellationToken ct) => new(
        await baseCurrency.GetCodeAsync(ct),
        [.. (await customers.ListNamesAsync(ct)).Select(c => new SalesCustomerChoiceDto(c.Code, c.Name, c.CurrencyCode, c.IsActive))],
        [.. (await inventory.ListItemsAsync(ct)).Select(i => new SalesChoiceDto(i.Code, i.Name, i.IsActive))],
        [.. (await inventory.ListWarehousesAsync(ct)).Select(w => new SalesChoiceDto(w.Code, w.Name, w.IsActive))],
        [.. (await accounts.ListActiveAsync(ct)).Where(a => a.Type == "Income").Select(a => new SalesChoiceDto(a.Code, a.Name, true))],
        [.. (await taxCodes.ListUsableAsync(ct)).Where(t => t.ForSales).Select(t => new SalesTaxChoiceDto(t.Code, t.Name, t.Rate))]);
}
