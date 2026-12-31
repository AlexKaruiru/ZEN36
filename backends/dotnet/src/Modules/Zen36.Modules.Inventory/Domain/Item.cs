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

    /// <summary>Not a place: holds what left one warehouse and did not arrive at the other yet. The system makes it, once, and nobody can name it in a document.</summary>
    public bool IsTransit { get; private set; }

    public static Warehouse Transit(string code) => new() { Code = code, Name = "On the way", IsTransit = true };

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

        if (IsTransit && !isActive)
        {
            return InvErrors.WarehouseIsTransit(Code);
        }

        Name = name.Trim();
        IsActive = isActive;
        return Result.Success();
    }
}

/// <summary>What belongs together on a shelf or in a report, such as Drinks.</summary>
public sealed class ItemGroup : AuditableEntity
{
    private ItemGroup() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static Result<ItemGroup> Create(string code, string name)
    {
        var normalized = Codes.Normalize(code);
        if (normalized.IsFailure)
        {
            return normalized.Error;
        }

        var group = new ItemGroup { Code = normalized.Value };
        var set = group.Update(name, true);
        return set.IsFailure ? set.Error : group;
    }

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

/// <summary>Several units sold as one, such as a carton of 24.</summary>
public sealed class ItemPack : Entity
{
    private ItemPack() { } // EF Core

    internal ItemPack(string name, decimal quantity, decimal? price)
    {
        Name = name;
        Set(quantity, price);
    }

    public Guid ItemId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Units in one pack.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Of the whole pack, tax included; null: the unit price times the quantity.</summary>
    public decimal? Price { get; private set; }

    internal void Set(decimal quantity, decimal? price) => (Quantity, Price) = (quantity, price);

    public decimal? PriceWith(decimal? unitPrice) => Price ?? (unitPrice is { } p ? decimal.Round(p * Quantity, 2, MidpointRounding.AwayFromZero) : null);
}

/// <summary>A barcode names one item, and either one unit of it or one of its packs.</summary>
public sealed class ItemBarcode : Entity
{
    private ItemBarcode() { } // EF Core

    internal ItemBarcode(string code, string? pack) => (Code, Pack) = (code, pack);

    public Guid ItemId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    /// <summary>Name of the pack; null for one unit.</summary>
    public string? Pack { get; internal set; }
}

public sealed record PackSpec(string Name, decimal Quantity, decimal? Price, IReadOnlyList<string> Barcodes);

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

    public const int MaxBarcodes = 20;

    public const int MaxPacks = 10;

    private readonly List<ItemPack> _packs = [];

    private readonly List<ItemBarcode> _barcodes = [];

    public string? GroupCode { get; private set; }

    /// <summary>Selling price of one unit, tax included, in the base currency; null: no fixed price.</summary>
    public decimal? Price { get; private set; }

    /// <summary>Tax on sales; null: none.</summary>
    public string? TaxCode { get; private set; }

    /// <summary>Kept in batches with an expiry date. The service changes it only while there is no stock.</summary>
    public bool TracksBatches { get; private set; }

    public void SetTracksBatches(bool tracks) => TracksBatches = tracks;

    /// <summary>Of one unit, in kg; null: not known. Freight can be shared by it.</summary>
    public decimal? Weight { get; private set; }

    public Result SetWeight(decimal? weight)
    {
        if (weight is <= 0 or > 1_000_000m || (weight is { } w && decimal.Round(w, 6) != w))
        {
            return InvErrors.WeightInvalid;
        }

        Weight = weight;
        return Result.Success();
    }

    public IReadOnlyList<ItemPack> Packs => _packs;

    /// <summary>Of the unit and of the packs.</summary>
    public IReadOnlyList<ItemBarcode> Barcodes => _barcodes;

    /// <summary>Replaces group, price, tax, barcodes and packs. The service checks that group and tax code exist and that no other item has a barcode.</summary>
    public Result SetSelling(string? groupCode, decimal? price, string? taxCode, IReadOnlyList<string> barcodes, IReadOnlyList<PackSpec> packs)
    {
        if (!PriceOk(price) || packs.Any(p => !PriceOk(p.Price)))
        {
            return InvErrors.PriceInvalid;
        }

        var names = packs.Select(p => (p.Name ?? string.Empty).Trim()).ToList();
        if (packs.Count > MaxPacks || names.Any(n => n.Length is 0 or > 20 || n.Equals(Unit, StringComparison.OrdinalIgnoreCase))
            || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count
            || packs.Any(p => p.Quantity is <= 0 or > 1_000_000m || decimal.Round(p.Quantity, 3) != p.Quantity))
        {
            return InvErrors.PackInvalid;
        }

        var codes = barcodes.Select(b => (Code: Barcode(b), Pack: (string?)null))
            .Concat(packs.SelectMany((p, i) => (p.Barcodes ?? []).Select(b => (Code: Barcode(b), Pack: (string?)names[i])))).ToList();
        if (codes.Count > MaxBarcodes || codes.Any(c => c.Code is null) || codes.Select(c => c.Code).Distinct().Count() != codes.Count)
        {
            return InvErrors.BarcodeInvalid;
        }

        GroupCode = string.IsNullOrWhiteSpace(groupCode) ? null : groupCode.Trim().ToUpperInvariant();
        Price = price;
        TaxCode = string.IsNullOrWhiteSpace(taxCode) ? null : taxCode.Trim().ToUpperInvariant();
        _packs.RemoveAll(p => !names.Contains(p.Name));
        foreach (var (pack, name) in packs.Zip(names))
        {
            if (_packs.Find(p => p.Name == name) is { } kept)
            {
                kept.Set(pack.Quantity, pack.Price);
            }
            else
            {
                _packs.Add(new ItemPack(name, pack.Quantity, pack.Price));
            }
        }

        _barcodes.RemoveAll(b => codes.TrueForAll(c => c.Code != b.Code));
        foreach (var (code, pack) in codes)
        {
            if (_barcodes.Find(b => b.Code == code) is { } kept)
            {
                kept.Pack = pack;
            }
            else
            {
                _barcodes.Add(new ItemBarcode(code!, pack));
            }
        }

        return Result.Success();
    }

    private static bool PriceOk(decimal? price) => price is null || (price > 0 && price < 1_000_000_000m && decimal.Round(price.Value, 2) == price);

    private static string? Barcode(string? typed)
    {
        var code = (typed ?? string.Empty).Trim().ToUpperInvariant();
        return code.Length is > 0 and <= 50 && code.All(c => c is > ' ' and <= '~') ? code : null;
    }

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
