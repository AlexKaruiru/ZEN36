using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Domain;

internal static partial class Codes
{
    public const int MaxLength = 30;

    public static Result<string> Normalize(string? code)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is > 0 and <= MaxLength && Pattern().IsMatch(normalized) ? normalized : InvErrors.CodeInvalid;
    }

    public static bool NameOk(string? name) => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 200;

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9._-]*$")]
    private static partial Regex Pattern();
}

/// <summary>A stores location. Stock is kept per item per warehouse.</summary>
public sealed class Warehouse : AuditableEntity
{
    private Warehouse() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static Result<Warehouse> Create(string code, string name)
    {
        var normalized = Codes.Normalize(code);
        if (normalized.IsFailure)
        {
            return normalized.Error;
        }

        var warehouse = new Warehouse { Code = normalized.Value };
        var set = warehouse.Update(name, true);
        return set.IsFailure ? set.Error : warehouse;
    }

    /// <summary>Deactivating is refused by the service while the warehouse holds stock.</summary>
    public Result Update(string name, bool isActive)
    {
        if (!Codes.NameOk(name))
        {
            return InvErrors.NameRequired;
        }

        Name = name.Trim();
        IsActive = isActive;
        return Result.Success();
    }
}

/// <summary>
/// A stocked item. Valued at weighted average cost per warehouse. The inventory account (Asset) carries its value;
/// count differences go to the adjustment account (Expense or Income). Accounts can change only while it has no stock.
/// </summary>
public sealed class Item : AuditableEntity
{
    private Item() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Unit { get; private set; } = string.Empty;

    public string InventoryAccountCode { get; private set; } = string.Empty;

    public string AdjustmentAccountCode { get; private set; } = string.Empty;

    /// <summary>When on-hand across all warehouses falls to this or below, the item shows on the reorder list.</summary>
    public decimal? ReorderLevel { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<Item> Create(string code, string name, string unit, string inventoryAccount, string adjustmentAccount, decimal? reorderLevel)
    {
        var normalized = Codes.Normalize(code);
        if (normalized.IsFailure)
        {
            return normalized.Error;
        }

        var item = new Item { Code = normalized.Value };
        var details = item.UpdateDetails(name, unit, reorderLevel, true);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var accounts = item.SetAccounts(inventoryAccount, adjustmentAccount);
        return accounts.IsFailure ? accounts.Error : item;
    }

    public Result UpdateDetails(string name, string unit, decimal? reorderLevel, bool isActive)
    {
        if (!Codes.NameOk(name))
        {
            return InvErrors.NameRequired;
        }

        if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length > 20)
        {
            return InvErrors.UnitRequired;
        }

        if (reorderLevel is < 0)
        {
            return InvErrors.ReorderLevelInvalid;
        }

        Name = name.Trim();
        Unit = unit.Trim();
        ReorderLevel = reorderLevel;
        IsActive = isActive;
        return Result.Success();
    }

    /// <summary>The service refuses this while the item has stock (its value sits in the old account).</summary>
    public Result SetAccounts(string inventoryAccount, string adjustmentAccount)
    {
        if (string.IsNullOrWhiteSpace(inventoryAccount) || string.IsNullOrWhiteSpace(adjustmentAccount) ||
            inventoryAccount.Trim().Length > 20 || adjustmentAccount.Trim().Length > 20)
        {
            return InvErrors.AccountsRequired;
        }

        InventoryAccountCode = inventoryAccount.Trim();
        AdjustmentAccountCode = adjustmentAccount.Trim();
        return Result.Success();
    }
}
