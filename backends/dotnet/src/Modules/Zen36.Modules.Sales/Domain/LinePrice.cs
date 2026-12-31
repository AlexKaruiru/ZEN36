using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Domain;

/// <param name="ItemCode">Stock line (issued from inventory on delivery); null for a service line.</param>
/// <param name="IncomeAccountCode">Income account credited when invoiced (every line).</param>
/// <param name="Price">Before the discount.</param>
/// <param name="AgreedPrice">What the customer pays by price list and terms; null: no price is kept for it.</param>
/// <param name="Offer">An offer to customers that comes off.</param>
public sealed record OrderLineInput(
    string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal Price, string? TaxCode, decimal DiscountPercent = 0, decimal? AgreedPrice = null,
    LineOfferPrice? Offer = null);

/// <param name="UnitPrice">What is paid for one with the offer, before tax.</param>
public sealed record LineOfferPrice(string Code, string Name, decimal UnitPrice);

/// <summary>
/// A checked line of a quote or order, and its price. The discount is taken off the unit price (6 decimals), so everything after the
/// order (delivery, invoice, return, credit note) works with one price.
/// </summary>
internal sealed record LinePrice(
    string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal BasePrice, decimal DiscountPercent, decimal UnitPrice, decimal? AgreedPrice,
    string? TaxCode, decimal Net, string? OfferCode, string? OfferName)
{
    public static Result<LinePrice> Check(OrderLineInput input, int lineNo, int decimals)
    {
        var item = string.IsNullOrWhiteSpace(input.ItemCode) ? null : input.ItemCode.Trim().ToUpperInvariant();
        var account = string.IsNullOrWhiteSpace(input.IncomeAccountCode) ? null : input.IncomeAccountCode.Trim();
        if (account is null || item?.Length > 30 || account.Length > 20
            || string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 200
            || input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity
            || input.Price < 0 || decimal.Round(input.Price, 6) != input.Price
            || input.TaxCode?.Trim().Length > 20)
        {
            return SalesErrors.LineInvalid(lineNo);
        }

        if (!IsDiscount(input.DiscountPercent))
        {
            return SalesErrors.DiscountInvalid;
        }

        var price = input.Offer?.UnitPrice ?? After(input.Price, input.DiscountPercent);
        return new LinePrice(
            item, account, input.Description.Trim(), input.Quantity, input.Price, input.DiscountPercent, price, input.AgreedPrice,
            string.IsNullOrWhiteSpace(input.TaxCode) ? null : input.TaxCode.Trim().ToUpperInvariant(),
            decimal.Round(input.Quantity * price, decimals, MidpointRounding.AwayFromZero), input.Offer?.Code, input.Offer?.Name);
    }

    public static bool IsDiscount(decimal percent) => percent is >= 0 and <= 100 && decimal.Round(percent, 2) == percent;

    public static decimal After(decimal price, decimal discountPercent) => decimal.Round(price * (100 - discountPercent) / 100, 6, MidpointRounding.AwayFromZero);
}
