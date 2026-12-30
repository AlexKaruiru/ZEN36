using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Application.Services;

// Not yet: offers for some shops or customers only, buy one item and get another, a limit per customer, vouchers, what an offer has cost.
public sealed class OfferService(IOfferRepository offers, IItemRepository items, IInvUnitOfWork unitOfWork, ICurrentUser currentUser, IApprovalPolicy approvals, IClock clock)
    : IOfferService, IOffers
{
    public async Task<IReadOnlyList<OfferDto>> ListAsync(CancellationToken cancellationToken) =>
        (await offers.ListAsync(cancellationToken)).Select(o => o.ToDto(clock.Today)).ToList();

    public async Task<Result<OfferDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await offers.GetAsync(id, false, cancellationToken) is { } offer ? offer.ToDto(clock.Today) : InvErrors.OfferNotFound(id);

    public async Task<IReadOnlyList<OfferOfDay>> OnAsync(DateOnly day, CancellationToken cancellationToken) =>
        (await offers.ListOnAsync(day, cancellationToken)).Where(o => o.RunsOn(day)).Select(o => o.ToRule()).ToList();

    public async Task<Result<OfferDto>> CreateAsync(SaveOfferRequest request, CancellationToken cancellationToken)
    {
        var terms = await TermsAsync(request, cancellationToken);
        if (terms.IsFailure)
        {
            return terms.Error;
        }

        return await unitOfWork.InTransactionAsync<OfferDto>(async ct =>
        {
            var created = Offer.Create($"OFF-{await unitOfWork.NextNumberAsync("OFF", ct):D6}", terms.Value);
            if (created.IsFailure)
            {
                return created.Error;
            }

            created.Value.ApplyApprovalPolicy(approvals, Offer.RecordType, currentUser, clock.UtcNow);
            offers.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto(clock.Today);
        }, cancellationToken);
    }

    public async Task<Result<OfferDto>> CorrectAsync(Guid id, SaveOfferRequest request, CancellationToken cancellationToken)
    {
        var terms = await TermsAsync(request, cancellationToken);
        return terms.IsFailure ? terms.Error : await ChangeAsync(id, offer =>
        {
            var corrected = offer.Correct(terms.Value);
            if (corrected.IsSuccess)
            {
                offer.ApplyApprovalPolicy(approvals, Offer.RecordType, currentUser, clock.UtcNow);
            }

            return corrected;
        }, cancellationToken);
    }

    public Task<Result<OfferDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, o => o.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<OfferDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, o => o.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt), cancellationToken);

    public Task<Result<OfferDto>> StopAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, o => o.Stop(currentUser.UserName ?? string.Empty, clock.UtcNow), cancellationToken);

    private Task<Result<OfferDto>> ChangeAsync(Guid id, Func<Offer, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<OfferDto>(async ct =>
        {
            await unitOfWork.LockAsync<Offer>([id], ct);
            if (await offers.GetAsync(id, true, ct) is not { } offer)
            {
                return InvErrors.OfferNotFound(id);
            }

            var changed = change(offer);
            if (changed.IsFailure)
            {
                return changed.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return offer.ToDto(clock.Today);
        }, cancellationToken);

    /// <summary>The items and groups it names must exist.</summary>
    private async Task<Result<OfferTerms>> TermsAsync(SaveOfferRequest r, CancellationToken cancellationToken)
    {
        static List<string> Codes(IReadOnlyList<string>? codes) => [.. (codes ?? []).Select(c => (c ?? string.Empty).Trim().ToUpperInvariant()).Distinct()];
        var (itemCodes, groupCodes) = (Codes(r.Items), Codes(r.Groups));
        var known = itemCodes.Count == 0 ? [] : (await items.GetByCodesAsync(itemCodes, cancellationToken)).Select(i => i.Code).ToHashSet();
        if (itemCodes.Find(c => !known.Contains(c)) is { } item)
        {
            return InvErrors.ItemNotFound(item);
        }

        var groups = groupCodes.Count == 0 ? [] : (await items.ListGroupsAsync(cancellationToken)).Select(g => g.Code).ToHashSet();
        if (groupCodes.Find(c => !groups.Contains(c)) is { } group)
        {
            return InvErrors.GroupNotFound(group);
        }

        return new OfferTerms(r.Name, r.Kind, r.Value, r.Quantity, r.FreeQuantity, r.FirstDay, r.LastDay, r.Days ?? [], r.From, r.To, itemCodes, groupCodes);
    }
}
