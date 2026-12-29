using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Services;

/// <summary>What the lines of a quote or order point to must exist: items, income accounts, tax codes.</summary>
public sealed class SaleLineChecks(IInventoryCatalog catalog, IChartOfAccounts chart, ITaxService taxes)
{
    private static readonly string[] Income = ["Income"];

    public async Task<Result> CheckAsync(IReadOnlyList<OrderLineRequest> lines, CancellationToken ct)
    {
        var codes = lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemCode)).Select(l => l.ItemCode!.Trim().ToUpperInvariant()).Distinct().ToList();
        var found = codes.Count == 0 ? [] : (await catalog.GetItemsAsync(codes, ct)).ToDictionary(i => i.Code);
        foreach (var code in codes)
        {
            if (!found.TryGetValue(code, out var item))
            {
                return SalesErrors.ItemNotFound(code);
            }

            if (!item.IsActive)
            {
                return SalesErrors.ItemInactive(code);
            }
        }

        var accounts = lines.Where(l => !string.IsNullOrWhiteSpace(l.IncomeAccountCode)).Select(l => (l.IncomeAccountCode.Trim(), Income)).Distinct().ToList();
        if (accounts.Count > 0)
        {
            var checkedAccounts = await chart.CheckAsync(accounts, ct);
            if (checkedAccounts.IsFailure)
            {
                return checkedAccounts;
            }
        }

        foreach (var taxCode in lines.Where(l => !string.IsNullOrWhiteSpace(l.TaxCode)).Select(l => l.TaxCode!.Trim().ToUpperInvariant()).Distinct())
        {
            var tax = await taxes.CalculateAsync(taxCode, 100m, inclusive: false, ct);
            if (tax.IsFailure)
            {
                return tax.Error;
            }
        }

        return Result.Success();
    }

    /// <summary>Stock lines leave from a warehouse.</summary>
    public async Task<Result> CheckWarehouseAsync(IReadOnlyList<OrderLineRequest> lines, string? warehouseCode, CancellationToken ct)
    {
        if (lines.All(l => string.IsNullOrWhiteSpace(l.ItemCode)))
        {
            return Result.Success();
        }

        if (string.IsNullOrWhiteSpace(warehouseCode))
        {
            return SalesErrors.WarehouseRequired;
        }

        return await catalog.GetWarehouseAsync(warehouseCode, ct) is { IsActive: true } ? Result.Success() : SalesErrors.WarehouseNotFound(warehouseCode);
    }

    /// <summary>What the lines are entered as, each with what the customer normally pays.</summary>
    public static List<OrderLineInput> Inputs(IReadOnlyList<OrderLineRequest> lines, PricesFor prices) =>
        lines.Select(l => new OrderLineInput(
            l.ItemCode, l.IncomeAccountCode, l.Description, l.Quantity, l.UnitPrice, l.TaxCode, l.DiscountPercent, prices.Agreed(l.ItemCode, l.Quantity))).ToList();
}
