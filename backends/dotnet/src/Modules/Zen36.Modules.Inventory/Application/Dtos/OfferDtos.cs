using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Inventory.Domain;

namespace Zen36.Modules.Inventory.Application.Dtos;

public sealed record OfferDto(
    Guid Id, string Code, string Name, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, DateOnly FirstDay, DateOnly LastDay, IReadOnlyList<DayOfWeek> Days,
    TimeOnly? From, TimeOnly? To, IReadOnlyList<string> Items, IReadOnlyList<string> Groups, OfferState State, DateTimeOffset? StoppedAt, string? StoppedBy, string Status,
    string? ChangedBy, DateTimeOffset ChangedAt, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks);

/// <param name="Value">Percent, or money with tax: see the kind.</param>
/// <param name="Quantity">From this many on; units in a set; units to buy.</param>
/// <param name="Days">Empty or left out: every day.</param>
/// <param name="Items">With the groups: what it is for. Both empty: everything.</param>
public sealed record SaveOfferRequest(
    string Name, OfferKind Kind, decimal Value, int? Quantity, int? FreeQuantity, DateOnly FirstDay, DateOnly LastDay, IReadOnlyList<DayOfWeek>? Days, TimeOnly? From, TimeOnly? To,
    IReadOnlyList<string>? Items, IReadOnlyList<string>? Groups);

internal static class OfferMapping
{
    public static OfferDto ToDto(this Offer o, DateOnly today) => new(
        o.Id, o.Code, o.Name, o.Kind, o.Value, o.Quantity, o.FreeQuantity, o.FirstDay, o.LastDay, [.. o.Days], o.FromTime, o.ToTime, [.. o.Items], [.. o.Groups],
        o.StateOn(today), o.StoppedAt, o.StoppedBy, o.Status.ToString(), o.Maker ?? o.CreatedBy, o.ChangedAt, o.VerifiedBy, o.VerifiedAt, o.VerifierRemarks);
}
