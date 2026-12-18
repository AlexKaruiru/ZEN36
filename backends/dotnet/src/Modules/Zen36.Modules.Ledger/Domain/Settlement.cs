namespace Zen36.Modules.Ledger.Domain;

/// <summary>A document (invoice or bill) allocated by a settlement, with the rate it was posted at.</summary>
public sealed record AllocationSpec(Guid DocumentId, decimal Amount);

/// <summary>
/// Base-currency split of a receipt (AR) or payment (AP). Allocated money clears the control account at each
/// document's own rate; the rest at the settlement rate. Difference = Cash - Control:
/// for a receipt, above 0 is a realised gain (credit FX); for a payment, above 0 is a realised loss (debit FX).
/// </summary>
public static class SettlementPosting
{
    public sealed record AllocatedDocument(decimal Amount, decimal DocumentRate);

    public sealed record Result(decimal Cash, decimal Control, decimal Difference);

    public static Result Split(decimal amount, decimal rate, IReadOnlyList<AllocatedDocument> allocated, Currency baseCurrency)
    {
        var cash = baseCurrency.Round(amount * rate);
        var unallocated = amount - allocated.Sum(a => a.Amount);
        var control = allocated.Sum(a => baseCurrency.Round(a.Amount * a.DocumentRate)) + baseCurrency.Round(unallocated * rate);
        return new Result(cash, control, cash - control);
    }
}
