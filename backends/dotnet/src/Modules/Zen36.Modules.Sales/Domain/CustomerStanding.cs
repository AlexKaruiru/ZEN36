namespace Zen36.Modules.Sales.Domain;

/// <summary>What a customer owes and would owe with an order, in the customer's currency, tax included, against what the company allows.</summary>
/// <param name="Limit">Most the customer may owe; null: no limit.</param>
/// <param name="Owes">Unpaid invoices, those waiting for approval included.</param>
/// <param name="OtherOrders">Approved orders that are not invoiced yet.</param>
/// <param name="ThisOrder">What of this order is not invoiced yet.</param>
/// <param name="Overdue">Of what is owed, past its due date.</param>
/// <param name="DaysLate">Of the oldest unpaid invoice; 0: nothing is late.</param>
/// <param name="DaysAllowed">From more days than this, no new order without an exception.</param>
public sealed record CustomerStanding(decimal? Limit, decimal Owes, decimal OtherOrders, decimal ThisOrder, decimal Overdue, int DaysLate, int DaysAllowed)
{
    public decimal WouldOwe => Owes + OtherOrders + ThisOrder;

    public bool OverLimit => WouldOwe > Limit;

    public bool TooLate => DaysLate > DaysAllowed;

    public bool IsGood => !OverLimit && !TooLate;

    /// <summary>Why someone has to allow it, for the refusal and to keep on the order.</summary>
    public string Reason => string.Join(' ', new[]
    {
        OverLimit ? FormattableString.Invariant($"Would owe {WouldOwe:#,##0.00}, at most {Limit:#,##0.00} is allowed.") : null,
        TooLate ? FormattableString.Invariant($"The oldest unpaid invoice is {DaysLate} days late, {Overdue:#,##0.00} in all.") : null,
    }.OfType<string>());
}

/// <summary>What an approved order still has to deliver.</summary>
public sealed record PromisedStock(Guid OrderId, string OrderNumber, DateTimeOffset ApprovedAt, string ItemCode, string WarehouseCode, decimal Quantity);

/// <summary>One item an order still has to deliver, against what its warehouse holds. Orders approved first are served first.</summary>
/// <param name="OnHand">What has expired is not counted.</param>
/// <param name="Reserved">For orders approved before this one.</param>
public sealed record OrderStock(string ItemCode, decimal Needed, decimal OnHand, decimal Reserved)
{
    public decimal Free => Math.Max(0, OnHand - Reserved);

    public decimal Missing => Math.Max(0, Needed - Free);
}
