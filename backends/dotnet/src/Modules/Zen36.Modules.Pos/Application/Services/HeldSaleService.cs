using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Application.Services;

/// <summary>Baskets set aside at the tills, see <see cref="HeldSale"/>.</summary>
public sealed class HeldSaleService(IPosRepository store, IPosUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock) : IHeldSaleService
{
    public async Task<Result<IReadOnlyList<HeldSaleDto>>> ListAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var place = await PlaceAsync(shiftId, cancellationToken);
        if (place.IsFailure)
        {
            return place.Error;
        }

        return (await store.ListHeldAsync(place.Value.Warehouse, cancellationToken)).Select(h => h.ToDto()).ToList();
    }

    public Task<Result<HeldSaleDto>> HoldAsync(Guid shiftId, HoldSaleRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<HeldSaleDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([shiftId], ct);
            var place = await PlaceAsync(shiftId, ct);
            if (place.IsFailure)
            {
                return place.Error;
            }

            var reference = request.ClientReference?.Trim() ?? string.Empty;
            if (await store.FindHeldAsync(reference, ct) is { } before)
            {
                return before.ToDto();
            }

            var lines = new List<HeldSaleLine>();
            foreach (var r in request.Lines ?? [])
            {
                var line = HeldSaleLine.Create(lines.Count + 1, r.ItemCode, r.Pack, r.Quantity, r.UnitPrice, r.TaxCode, r.PriceChanged);
                if (line.IsFailure)
                {
                    return line.Error;
                }

                lines.Add(line.Value);
            }

            var held = HeldSale.Create(place.Value.Shift, place.Value.Warehouse, reference, request.Note, lines);
            if (held.IsFailure)
            {
                return held.Error;
            }

            store.Add(held.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return held.Value.ToDto();
        }, cancellationToken);

    public Task<Result<HeldSaleDto>> RecallAsync(Guid shiftId, Guid heldId, CancellationToken cancellationToken) =>
        EndAsync(shiftId, heldId, (held, shift) => held.Recall(shift, currentUser.UserName ?? string.Empty, clock.UtcNow), cancellationToken);

    public Task<Result<HeldSaleDto>> DiscardAsync(Guid shiftId, Guid heldId, CancellationToken cancellationToken) =>
        EndAsync(shiftId, heldId, (held, shift) => held.Discard(shift, currentUser.UserName ?? string.Empty, clock.UtcNow), cancellationToken);

    private Task<Result<HeldSaleDto>> EndAsync(Guid shiftId, Guid heldId, Func<HeldSale, Shift, Result> end, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<HeldSaleDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([shiftId], ct);
            var place = await PlaceAsync(shiftId, ct);
            if (place.IsFailure)
            {
                return place.Error;
            }

            await unitOfWork.LockAsync<HeldSale>([heldId], ct); // two tills at once: the second finds it gone
            if (await store.GetHeldAsync(heldId, ct) is not { } held || held.WarehouseCode != place.Value.Warehouse)
            {
                return PosErrors.HeldSaleNotFound(heldId);
            }

            var ended = end(held, place.Value.Shift);
            if (ended.IsFailure)
            {
                return ended.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return held.ToDto();
        }, cancellationToken);

    /// <summary>The shift, if this user may work on it, and the warehouse its till sells from.</summary>
    private async Task<Result<(Shift Shift, string Warehouse)>> PlaceAsync(Guid shiftId, CancellationToken ct)
    {
        if (await store.GetShiftAsync(shiftId, false, ct) is not { } shift)
        {
            return PosErrors.ShiftNotFound(shiftId);
        }

        if (!shift.IsOf(currentUser.UserName) && !currentUser.HasPermission(PosService.AllShifts))
        {
            return PosErrors.ShiftNotYours(shift.Number);
        }

        return (shift, (await store.GetTillAsync(shift.TillCode, ct))!.WarehouseCode);
    }
}
