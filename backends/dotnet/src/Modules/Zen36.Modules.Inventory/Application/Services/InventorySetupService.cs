using FluentValidation;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Application.Validators;
using Zen36.Modules.Inventory.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Application.Services;

// Not yet: default accounts per item group, packs on purchase and stock papers, variants, serial/batch tracking.
public sealed class InventorySetupService(
    IWarehouseRepository warehouses,
    IItemRepository items,
    IChartOfAccounts chart,
    IAccountList accountList,
    ITaxCodeList taxCodes,
    IInvUnitOfWork unitOfWork,
    IValidator<CreateWarehouseRequest> warehouseValidator,
    IValidator<CreateItemRequest> itemValidator) : IInventorySetupService
{
    public async Task<IReadOnlyList<ItemTaxCodeDto>> ListTaxCodesAsync(CancellationToken cancellationToken) =>
        (await taxCodes.ListUsableAsync(cancellationToken)).Where(t => t.ForSales).Select(t => new ItemTaxCodeDto(t.Code, t.Name, t.Rate)).ToList();

    public async Task<IReadOnlyList<StockAccountDto>> ListAccountsAsync(CancellationToken cancellationToken) =>
        (await accountList.ListActiveAsync(cancellationToken)).Select(a => new StockAccountDto(a.Code, a.Name, a.Type)).ToList();

    public async Task<IReadOnlyList<WarehouseDto>> ListWarehousesAsync(CancellationToken cancellationToken) =>
        (await warehouses.ListAsync(cancellationToken)).Select(w => w.ToDto()).ToList();

    public async Task<Result<WarehouseDto>> GetWarehouseAsync(string code, CancellationToken cancellationToken) =>
        await warehouses.GetAsync(Normalize(code), false, cancellationToken) is { } w ? w.ToDto() : InvErrors.WarehouseNotFound(code);

    public async Task<Result<WarehouseDto>> CreateWarehouseAsync(CreateWarehouseRequest request, CancellationToken cancellationToken)
    {
        var validation = await warehouseValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = Warehouse.Create(request.Code, request.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var warehouse = created.Value;
        if (await warehouses.GetAsync(warehouse.Code, false, cancellationToken) is not null)
        {
            return InvErrors.WarehouseExists(warehouse.Code);
        }

        warehouses.Add(warehouse);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? warehouse.ToDto() : InvErrors.WarehouseExists(warehouse.Code);
    }

    public async Task<Result<WarehouseDto>> UpdateWarehouseAsync(string code, UpdateWarehouseRequest request, CancellationToken cancellationToken)
    {
        var warehouse = await warehouses.GetAsync(Normalize(code), true, cancellationToken);
        if (warehouse is null)
        {
            return InvErrors.WarehouseNotFound(code);
        }

        if (warehouse.IsActive && !request.IsActive && await warehouses.HasStockAsync(warehouse.Id, cancellationToken))
        {
            return InvErrors.WarehouseHasStock(warehouse.Code);
        }

        var updated = warehouse.Update(request.Name, request.IsActive);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return warehouse.ToDto();
    }

    public async Task<IReadOnlyList<ItemDto>> ListItemsAsync(bool includeInactive, CancellationToken cancellationToken) =>
        (await items.ListAsync(includeInactive, cancellationToken)).Select(i => i.ToDto()).ToList();

    public async Task<Result<ItemDto>> GetItemAsync(string code, CancellationToken cancellationToken) =>
        await items.GetAsync(Normalize(code), false, cancellationToken) is { } i ? i.ToDto() : InvErrors.ItemNotFound(code);

    public Task<Result<ImportResult>> ImportItemsAsync(ImportRequest<CreateItemRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, CreateItemAsync, cancellationToken);

    public async Task<Result<ItemDto>> CreateItemAsync(CreateItemRequest request, CancellationToken cancellationToken)
    {
        var validation = await itemValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = Item.Create(request.Code, request.Name, request.Unit, request.InventoryAccountCode, request.AdjustmentAccountCode, request.ReorderLevel);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var item = created.Value;
        var accounts = await CheckAccountsAsync(item, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        if (await items.GetAsync(item.Code, false, cancellationToken) is not null)
        {
            return InvErrors.ItemExists(item.Code);
        }

        var selling = await ApplySellingAsync(
            item, new ItemSellingRequest(request.GroupCode, request.Price, request.TaxCode, string.IsNullOrWhiteSpace(request.Barcode) ? [] : [request.Barcode], []), cancellationToken);
        if (selling.IsFailure)
        {
            return selling.Error;
        }

        item.SetTracksBatches(request.TracksBatches ?? false);
        var weight = item.SetWeight(request.Weight);
        if (weight.IsFailure)
        {
            return weight.Error;
        }

        items.Add(item);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? item.ToDto() : InvErrors.ItemExists(item.Code);
    }

    public async Task<Result<ItemDto>> SetSellingAsync(string code, ItemSellingRequest request, CancellationToken cancellationToken)
    {
        if (await items.GetAsync(Normalize(code), true, cancellationToken) is not { } item)
        {
            return InvErrors.ItemNotFound(code);
        }

        var set = await ApplySellingAsync(item, request, cancellationToken);
        if (set.IsFailure)
        {
            return set.Error;
        }

        // Somebody gave another item the same barcode in this very moment.
        if (await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return item.ToDto();
        }

        var taken = await items.FindTakenAsync(item.Id, item.Barcodes.Select(b => b.Code).ToList(), cancellationToken);
        return taken is null ? InvErrors.BarcodeInvalid : InvErrors.BarcodeTaken(taken.Code, taken.ItemCode);
    }

    private async Task<Result> ApplySellingAsync(Item item, ItemSellingRequest r, CancellationToken cancellationToken)
    {
        var (groupBefore, taxBefore) = (item.GroupCode, item.TaxCode);
        var set = item.SetSelling(
            r.GroupCode, r.Price, r.TaxCode, r.Barcodes ?? [], (r.Packs ?? []).Select(p => new PackSpec(p.Name, p.Quantity, p.Price, p.Barcodes ?? [])).ToList());
        if (set.IsFailure)
        {
            return set;
        }

        // What it had already may stay, also when it is no longer in use.
        if (item.GroupCode is { } group && group != groupBefore && await items.GetGroupAsync(group, false, cancellationToken) is not { IsActive: true })
        {
            return InvErrors.GroupNotFound(group);
        }

        if (item.TaxCode is { } tax && tax != taxBefore && !(await taxCodes.ListUsableAsync(cancellationToken)).Any(t => t.Code == tax && t.ForSales))
        {
            return InvErrors.TaxCodeUnusable(tax);
        }

        return await items.FindTakenAsync(item.Id, [item.Code, .. item.Barcodes.Select(b => b.Code)], cancellationToken) is { } taken
            ? InvErrors.BarcodeTaken(taken.Code, taken.ItemCode)
            : Result.Success();
    }

    public async Task<IReadOnlyList<ItemGroupDto>> ListGroupsAsync(CancellationToken cancellationToken) =>
        (await items.ListGroupsAsync(cancellationToken)).Select(g => g.ToDto()).ToList();

    public async Task<Result<ItemGroupDto>> CreateGroupAsync(CreateItemGroupRequest request, CancellationToken cancellationToken)
    {
        var created = ItemGroup.Create(request.Code, request.Name);
        if (created.IsFailure)
        {
            return created.Error;
        }

        items.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? created.Value.ToDto() : InvErrors.GroupExists(created.Value.Code);
    }

    public async Task<Result<ItemGroupDto>> UpdateGroupAsync(string code, UpdateItemGroupRequest request, CancellationToken cancellationToken)
    {
        if (await items.GetGroupAsync(Normalize(code), true, cancellationToken) is not { } group)
        {
            return InvErrors.GroupNotFound(code);
        }

        var updated = group.Update(request.Name, request.IsActive);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return group.ToDto();
    }

    public Task<Result<ItemDto>> UpdateItemAsync(string code, UpdateItemRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ItemDto>(async ct =>
        {
            // Stock posting takes the same lock, so "has stock" cannot change under us.
            await unitOfWork.LockAsync(StockService.PostingLock, ct);
            var item = await items.GetAsync(Normalize(code), true, ct);
            if (item is null)
            {
                return InvErrors.ItemNotFound(code);
            }

            var accountsChange = item.InventoryAccountCode != request.InventoryAccountCode?.Trim() || item.AdjustmentAccountCode != request.AdjustmentAccountCode?.Trim();
            var batchesChange = request.TracksBatches is { } tracks && tracks != item.TracksBatches;
            if ((accountsChange || batchesChange || (item.IsActive && !request.IsActive)) && await items.HasStockAsync(item.Id, ct))
            {
                return InvErrors.ItemHasStock(item.Code);
            }

            var details = item.UpdateDetails(request.Name, request.Unit, request.ReorderLevel, request.IsActive);
            if (details.IsFailure)
            {
                return details.Error;
            }

            item.SetTracksBatches(request.TracksBatches ?? item.TracksBatches);
            var weight = item.SetWeight(request.Weight);
            if (weight.IsFailure)
            {
                return weight.Error;
            }

            if (accountsChange)
            {
                var set = item.SetAccounts(request.InventoryAccountCode ?? string.Empty, request.AdjustmentAccountCode ?? string.Empty);
                if (set.IsFailure)
                {
                    return set.Error;
                }

                var accounts = await CheckAccountsAsync(item, ct);
                if (accounts.IsFailure)
                {
                    return accounts.Error;
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
            return item.ToDto();
        }, cancellationToken);

    private Task<Result> CheckAccountsAsync(Item item, CancellationToken cancellationToken) =>
        chart.CheckAsync([(item.InventoryAccountCode, AccountChecks.Asset), (item.AdjustmentAccountCode, AccountChecks.IncomeOrExpense)], cancellationToken);

    private static string Normalize(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();
}

internal static class AccountChecks
{
    public static readonly string[] Asset = ["Asset"];

    public static readonly string[] IncomeOrExpense = ["Income", "Expense"];

    /// <summary>Credited by a receipt: bank, payables clearing, or an equity/clearing account for opening stock.</summary>
    public static readonly string[] ReceiptSource = ["Asset", "Liability", "Equity"];

    /// <summary>Debited by an issue: an expense, or an asset such as work in progress.</summary>
    public static readonly string[] IssueTarget = ["Expense", "Asset"];

    /// <summary>Each code must exist in the chart of accounts, be active and be one of the allowed types.</summary>
    public static async Task<Result> CheckAsync(this IChartOfAccounts chart, IReadOnlyList<(string Code, string[] Types)> wanted, CancellationToken cancellationToken)
    {
        var found = (await chart.GetAsync(wanted.Select(w => w.Code.Trim()).Distinct().ToList(), cancellationToken)).ToDictionary(a => a.Code);
        foreach (var (code, types) in wanted)
        {
            if (!found.TryGetValue(code.Trim(), out var account))
            {
                return InvErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return InvErrors.AccountInactive(code);
            }

            if (!types.Contains(account.Type))
            {
                return InvErrors.AccountWrongType(code, string.Join(" or ", types));
            }
        }

        return Result.Success();
    }
}
