using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Domain;

/// <summary>
/// Prices of items in one currency, before tax. The default list of a currency is for everybody; a customer can have a list of their own
/// (<see cref="CustomerTerms"/>), where the default one fills what it does not have. It only proposes: an order keeps the price it was made with.
/// </summary>
public sealed partial class PriceList : AuditableEntity
{
    public const int MaxChanges = 2000;

    [GeneratedRegex("^[A-Z0-9_-]{1,20}$")]
    private static partial Regex CodePattern();

    private readonly List<ListPrice> _prices = [];

    private PriceList() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    /// <summary>At most one active list of a currency.</summary>
    public bool IsDefault { get; private set; }

    public bool IsActive { get; private set; } = true;

    public IReadOnlyList<ListPrice> Prices => _prices;

    public static Result<PriceList> Create(string? code, string? name, string? currencyCode)
    {
        var cleanCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        var currency = (currencyCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodePattern().IsMatch(cleanCode) || currency.Length != 3)
        {
            return SalesErrors.PriceListInvalid;
        }

        var list = new PriceList { Code = cleanCode, CurrencyCode = currency };
        var named = list.Update(name, true);
        return named.IsFailure ? named.Error : list;
    }

    public Result Update(string? name, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return SalesErrors.PriceListInvalid;
        }

        Name = name.Trim();
        IsActive = isActive;
        IsDefault &= isActive;
        return Result.Success();
    }

    public void SetDefault(bool isDefault) => IsDefault = isDefault && IsActive;

    /// <summary>A price from a day on, for a quantity and more. The same item, quantity and day again: corrected.</summary>
    public Result SetPrice(string itemCode, decimal minQuantity, DateOnly effectiveFrom, decimal unitPrice)
    {
        if (minQuantity < 0 || decimal.Round(minQuantity, 4) != minQuantity || unitPrice < 0 || decimal.Round(unitPrice, 6) != unitPrice)
        {
            return SalesErrors.PriceInvalid(itemCode);
        }

        if (_prices.Find(p => p.ItemCode == itemCode && p.MinQuantity == minQuantity && p.EffectiveFrom == effectiveFrom) is { } same)
        {
            same.Correct(unitPrice);
        }
        else
        {
            _prices.Add(new ListPrice(Id, itemCode, minQuantity, effectiveFrom, unitPrice));
        }

        return Result.Success();
    }

    public bool RemovePrice(Guid priceId) => _prices.RemoveAll(p => p.Id == priceId) > 0;

    /// <summary>The prices in force on a day: for each item and quantity the one that started last.</summary>
    public IEnumerable<ListPrice> On(DateOnly date) =>
        _prices.Where(p => p.EffectiveFrom <= date).GroupBy(p => (p.ItemCode, p.MinQuantity)).Select(g => g.MaxBy(p => p.EffectiveFrom)!);
}

public sealed class ListPrice : AuditableEntity
{
    private ListPrice() { } // EF Core

    internal ListPrice(Guid priceListId, string itemCode, decimal minQuantity, DateOnly effectiveFrom, decimal unitPrice)
    {
        PriceListId = priceListId;
        ItemCode = itemCode;
        MinQuantity = minQuantity;
        EffectiveFrom = effectiveFrom;
        UnitPrice = unitPrice;
    }

    public Guid PriceListId { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    /// <summary>0: for any quantity.</summary>
    public decimal MinQuantity { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public decimal UnitPrice { get; private set; }

    internal void Correct(decimal unitPrice) => UnitPrice = unitPrice;
}

/// <summary>What was agreed with a customer: a price list of their own, a discount on every line, or both.</summary>
public sealed class CustomerTerms : AuditableEntity
{
    private CustomerTerms() { } // EF Core

    public CustomerTerms(string customerCode) => CustomerCode = customerCode;

    public string CustomerCode { get; private set; } = string.Empty;

    public Guid? PriceListId { get; private set; }

    public decimal DiscountPercent { get; private set; }

    public Result Set(Guid? priceListId, decimal discountPercent)
    {
        if (!LinePrice.IsDiscount(discountPercent))
        {
            return SalesErrors.DiscountInvalid;
        }

        PriceListId = priceListId;
        DiscountPercent = discountPercent;
        return Result.Success();
    }
}

/// <summary>The prices for one customer (or anybody) on a day.</summary>
/// <param name="List">The customer's own list, else the default one; null: there is none.</param>
public sealed record PricesFor(PriceList? List, decimal DiscountPercent, IReadOnlyList<ListPrice> Prices)
{
    /// <summary>What is paid for this many, the customer's discount taken off; null when no price is kept.</summary>
    public decimal? Agreed(string? itemCode, decimal quantity) =>
        itemCode is not null
        && Prices.Where(p => p.ItemCode == itemCode.Trim().ToUpperInvariant() && p.MinQuantity <= quantity).MaxBy(p => p.MinQuantity) is { } price
            ? LinePrice.After(price.UnitPrice, DiscountPercent)
            : null;
}
