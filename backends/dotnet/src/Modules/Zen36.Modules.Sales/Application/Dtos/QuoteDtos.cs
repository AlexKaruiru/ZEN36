using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Application.Dtos;

/// <param name="CustomerCode">Null: not a customer yet; then <c>CustomerName</c> and <c>CurrencyCode</c> say who and in what.</param>
/// <param name="WithOffers">Takes off the offers of the day of the quote, on lines at the customer's normal price.</param>
public sealed record CreateSalesQuoteRequest(
    string? CustomerCode, string? CustomerName, string? CurrencyCode, DateOnly QuoteDate, DateOnly ValidUntil, string? Reference, string? Notes, IReadOnlyList<OrderLineRequest> Lines,
    bool WithOffers = false);

public sealed record DeclineQuoteRequest(string Reason);

public sealed record ExtendQuoteRequest(DateOnly ValidUntil);

public sealed record SalesQuoteLineDto(
    int LineNo, string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal BasePrice, decimal DiscountPercent, decimal UnitPrice, decimal? AgreedPrice,
    string? TaxCode, decimal Net, decimal Tax, string? OfferCode, string? OfferName);

public sealed record SalesQuoteDto(
    Guid Id, string Number, string? CustomerCode, string CustomerName, string CurrencyCode, DateOnly QuoteDate, DateOnly ValidUntil, string? Reference, string? Notes,
    QuoteOutcome Outcome, string? DeclineReason, Guid? OrderId, string? OrderNumber, decimal NetTotal, decimal TaxTotal,
    ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt,
    IReadOnlyList<SalesQuoteLineDto> Lines);

public sealed record CreatePriceListRequest(string Code, string Name, string CurrencyCode, bool IsDefault);

public sealed record UpdatePriceListRequest(string Name, bool IsDefault, bool IsActive);

/// <param name="MinQuantity">0: for any quantity.</param>
public sealed record PriceRequest(string ItemCode, decimal MinQuantity, DateOnly EffectiveFrom, decimal UnitPrice);

public sealed record SetPricesRequest(IReadOnlyList<PriceRequest> Prices);

public sealed record PriceListDto(string Code, string Name, string CurrencyCode, bool IsDefault, bool IsActive, int Customers);

public sealed record ListPriceDto(Guid Id, string ItemCode, decimal MinQuantity, DateOnly EffectiveFrom, decimal UnitPrice, string LastChangedBy);

public sealed record PriceListPricesDto(PriceListDto List, IReadOnlyList<ListPriceDto> Prices);

/// <summary>No list and no discount: the customer has no terms of their own.</summary>
public sealed record SetCustomerTermsRequest(string? PriceListCode, decimal DiscountPercent);

public sealed record CustomerTermsDto(string CustomerCode, string? PriceListCode, decimal DiscountPercent);

public sealed record SalePriceDto(string ItemCode, decimal MinQuantity, decimal UnitPrice);

/// <param name="Value">Percent, or money with tax. <c>Items</c>: none for everything.</param>
public sealed record SaleOfferDto(string Code, string Name, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, IReadOnlyCollection<string> Items);

/// <summary>What to propose on a quote or order: the price for the highest quantity reached, less the discount.</summary>
public sealed record SalePricesDto(string? PriceListCode, string? PriceListName, decimal DiscountPercent, IReadOnlyList<SalePriceDto> Prices, IReadOnlyList<SaleOfferDto> Offers);

public sealed record SalesChoiceDto(string Code, string Name, bool IsActive);

/// <param name="TaxCode">The tax it is normally sold with; a form fills it in.</param>
public sealed record SalesItemChoiceDto(string Code, string Name, bool IsActive, string? TaxCode);

public sealed record SalesCustomerChoiceDto(string Code, string Name, string CurrencyCode, bool IsActive);

public sealed record SalesTaxChoiceDto(string Code, string Name, decimal Rate);

/// <summary>Items, warehouses and customers also when no longer in use: old records still name them.</summary>
public sealed record SalesChoicesDto(
    string? BaseCurrencyCode, IReadOnlyList<SalesCustomerChoiceDto> Customers, IReadOnlyList<SalesItemChoiceDto> Items, IReadOnlyList<SalesChoiceDto> Warehouses,
    IReadOnlyList<SalesChoiceDto> IncomeAccounts, IReadOnlyList<SalesTaxChoiceDto> TaxCodes);

internal static class QuoteMappings
{
    public static SalesQuoteDto ToDto(this SalesQuote q) => new(
        q.Id, q.Number, q.CustomerCode, q.CustomerName, q.CurrencyCode, q.QuoteDate, q.ValidUntil, q.Reference, q.Notes,
        q.Outcome, q.DeclineReason, q.OrderId, q.OrderNumber, q.NetTotal, q.TaxTotal,
        q.Status, q.VerifiedBy, q.VerifiedAt, q.VerifierRemarks, q.CreatedBy, q.CreatedAt, q.Maker, q.ChangedAt,
        q.Lines.OrderBy(l => l.LineNo).Select(l => new SalesQuoteLineDto(
            l.LineNo, l.ItemCode, l.IncomeAccountCode, l.Description, l.Quantity, l.BasePrice, l.DiscountPercent, l.UnitPrice, l.AgreedPrice, l.TaxCode, l.Net, l.Tax, l.OfferCode, l.OfferName)).ToList());

    public static PriceListDto ToDto(this PriceList l, int customers) => new(l.Code, l.Name, l.CurrencyCode, l.IsDefault, l.IsActive, customers);

    public static PriceListPricesDto WithPrices(this PriceList l, int customers) => new(
        l.ToDto(customers),
        l.Prices.OrderBy(p => p.ItemCode, StringComparer.Ordinal).ThenBy(p => p.MinQuantity).ThenByDescending(p => p.EffectiveFrom)
            .Select(p => new ListPriceDto(p.Id, p.ItemCode, p.MinQuantity, p.EffectiveFrom, p.UnitPrice, p.LastChangedBy)).ToList());
}
