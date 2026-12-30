using Zen36.Modules.Inventory.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Domain;

/// <summary>What an offer is, as entered.</summary>
/// <param name="Days">Days of the week; empty: every day.</param>
public sealed record OfferTerms(
    string? Name, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, DateOnly FirstDay, DateOnly LastDay, IReadOnlyList<DayOfWeek> Days, TimeOnly? From, TimeOnly? To,
    IReadOnlyList<string> Items, IReadOnlyList<string> Groups);

/// <summary>
/// An offer to customers for a time: a percentage or an amount off, three for the price of two. Someone else approves it before it runs; a
/// correction waits for approval again, and the offer does not run until then. A receipt keeps the offers it was sold with.
/// </summary>
public sealed class Offer : ApprovableEntity
{
    public const string RecordType = "inv.offer";

    public const int MaxScopes = 500;

    private readonly List<OfferScope> _scopes = [];

    private Offer() { } // EF Core

    /// <summary>Given by the system: OFF-000001.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>What the customer reads on the receipt.</summary>
    public string Name { get; private set; } = string.Empty;

    public OfferKind Kind { get; private set; }

    /// <inheritdoc cref="OfferKind"/>
    public decimal Value { get; private set; }

    public int? Quantity { get; private set; }

    public int? FreeQuantity { get; private set; }

    public DateOnly FirstDay { get; private set; }

    public DateOnly LastDay { get; private set; }

    /// <summary>Bit 0 = Sunday to bit 6 = Saturday; 127: every day.</summary>
    public int DaysMask { get; private set; } = EveryDay;

    public TimeOnly? FromTime { get; private set; }

    public TimeOnly? ToTime { get; private set; }

    /// <summary>Stopped before its last day; it does not come back.</summary>
    public DateTimeOffset? StoppedAt { get; private set; }

    public string? StoppedBy { get; private set; }

    /// <summary>None: everything the shop sells.</summary>
    public IReadOnlyList<OfferScope> Scopes => _scopes;

    public const int EveryDay = 127;

    public IEnumerable<DayOfWeek> Days => Enum.GetValues<DayOfWeek>().Where(RunsOn);

    public IEnumerable<string> Items => _scopes.Where(s => s.ItemCode != null).Select(s => s.ItemCode!).Order(StringComparer.Ordinal);

    public IEnumerable<string> Groups => _scopes.Where(s => s.GroupCode != null).Select(s => s.GroupCode!).Order(StringComparer.Ordinal);

    private bool RunsOn(DayOfWeek day) => (DaysMask & (1 << (int)day)) != 0;

    public static Result<Offer> Create(string code, OfferTerms terms)
    {
        var offer = new Offer { Code = code };
        var set = offer.Set(terms);
        return set.IsFailure ? set.Error : offer;
    }

    public Result Correct(OfferTerms terms)
    {
        if (StoppedAt is not null)
        {
            return InvErrors.OfferStopped(Code);
        }

        var set = Set(terms);
        if (set.IsSuccess)
        {
            MarkEdited();
        }

        return set;
    }

    private Result Set(OfferTerms t)
    {
        if (string.IsNullOrWhiteSpace(t.Name) || t.Name.Trim().Length > 60)
        {
            return InvErrors.OfferNameInvalid;
        }

        var valueFits = t.Value > 0 && decimal.Round(t.Value, 2) == t.Value && (t.Kind is OfferKind.AmountOff or OfferKind.SetPrice || t.Value <= 100);
        var countsFit = t.Kind switch
        {
            OfferKind.SetPrice => t is { Quantity: >= 2 and <= 1000, FreeQuantity: null },
            OfferKind.BuyGet => t is { Quantity: >= 1 and <= 1000, FreeQuantity: >= 1 and <= 1000 },
            _ => t is { Quantity: null or (>= 1 and <= 1000), FreeQuantity: null },
        };
        if (!Enum.IsDefined(t.Kind) || !valueFits || !countsFit)
        {
            return InvErrors.OfferValueInvalid;
        }

        if (t.LastDay < t.FirstDay || (t.From is not null && t.To is not null && t.To <= t.From))
        {
            return InvErrors.OfferTimeInvalid;
        }

        if (t.Items.Count + t.Groups.Count > MaxScopes)
        {
            return InvErrors.OfferTooWide;
        }

        (Name, Kind, Value, Quantity, FreeQuantity) = (t.Name.Trim(), t.Kind, t.Value, t.Quantity, t.FreeQuantity);
        (FirstDay, LastDay, FromTime, ToTime) = (t.FirstDay, t.LastDay, t.From, t.To);
        DaysMask = t.Days.Count == 0 ? EveryDay : t.Days.Aggregate(0, (mask, day) => mask | (1 << (int)day));
        _scopes.RemoveAll(s => s.ItemCode is { } i ? !t.Items.Contains(i) : !t.Groups.Contains(s.GroupCode!));
        _scopes.AddRange(t.Items.Except(Items.ToList()).Select(i => new OfferScope(Id, i, null)));
        _scopes.AddRange(t.Groups.Except(Groups.ToList()).Select(g => new OfferScope(Id, null, g)));
        return Result.Success();
    }

    /// <summary>At once, and without approval: a wrong price on the shelf must not wait.</summary>
    public Result Stop(string user, DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Approved || StoppedAt is not null)
        {
            return InvErrors.OfferNotRunning(Code);
        }

        (StoppedAt, StoppedBy) = (now, user);
        return Result.Success();
    }

    /// <summary>Whether it runs at some hour of this day.</summary>
    public bool RunsOn(DateOnly day) =>
        Status == ApprovalStatus.Approved && StoppedAt is null && day >= FirstDay && day <= LastDay && RunsOn(day.DayOfWeek);

    public OfferState StateOn(DateOnly today) =>
        StoppedAt is not null ? OfferState.Stopped
        : Status == ApprovalStatus.Rejected ? OfferState.Rejected
        : Status != ApprovalStatus.Approved ? OfferState.Waiting
        : today < FirstDay ? OfferState.Coming
        : today > LastDay ? OfferState.Ended : OfferState.Running;

    public OfferOfDay ToRule() => new(new OfferRule(Code, Name, Kind, Value, Quantity, FreeQuantity, [.. Items], [.. Groups]), FromTime, ToTime);
}

public enum OfferState
{
    Waiting,
    Rejected,
    Coming,
    Running,
    Ended,
    Stopped,
}

/// <summary>An item or a whole group that an offer is for.</summary>
public sealed class OfferScope : Entity
{
    private OfferScope() { } // EF Core

    internal OfferScope(Guid offerId, string? itemCode, string? groupCode) => (OfferId, ItemCode, GroupCode) = (offerId, itemCode, groupCode);

    public Guid OfferId { get; private set; }

    public string? ItemCode { get; private set; }

    public string? GroupCode { get; private set; }
}
