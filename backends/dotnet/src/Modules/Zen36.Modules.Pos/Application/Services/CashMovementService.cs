using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Application.Services;

/// <summary>Cash into and out of the drawer other than by selling, see <see cref="CashMovement"/>. The shift books it when it closes.</summary>
public sealed class CashMovementService(IPosRepository store, IPosUnitOfWork unitOfWork, IChartOfAccounts chart, ICurrentUser currentUser) : ICashMovementService
{
    public async Task<IReadOnlyList<CashReasonDto>> ListReasonsAsync(CancellationToken cancellationToken) =>
        (await store.ListCashReasonsAsync(cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<CashReasonDto>> CreateReasonAsync(CreateCashReasonRequest r, CancellationToken cancellationToken)
    {
        var created = CashReason.Create(r.Code, r.Name, r.Direction, r.AccountCode, r.Limit);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var reason = created.Value;
        var account = (await chart.GetAsync([reason.AccountCode], cancellationToken)).SingleOrDefault(a => a.Code == reason.AccountCode);
        if (account is not { IsActive: true } || (await store.ListTillsAsync(cancellationToken)).Any(t => t.CashAccountCode == reason.AccountCode))
        {
            return PosErrors.CashReasonAccountInvalid(reason.AccountCode);
        }

        if (await store.GetCashReasonAsync(reason.Code, cancellationToken) is not null)
        {
            return PosErrors.CashReasonExists(reason.Code);
        }

        store.Add(reason);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? reason.ToDto() : PosErrors.CashReasonExists(reason.Code);
    }

    public async Task<Result<CashReasonDto>> SetReasonActiveAsync(string code, SetActiveRequest request, CancellationToken cancellationToken)
    {
        if (await store.GetCashReasonAsync(code.Trim().ToUpperInvariant(), cancellationToken) is not { } reason)
        {
            return PosErrors.CashReasonNotFound(code);
        }

        reason.SetActive(request.IsActive);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return reason.ToDto();
    }

    public async Task<Result<IReadOnlyList<CashMovementDto>>> ListAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var shift = await ShiftAsync(shiftId, cancellationToken);
        return shift.IsFailure ? shift.Error : (await store.ListCashMovementsAsync(shiftId, cancellationToken)).Select(m => m.ToDto()).ToList();
    }

    public Task<Result<CashMovementDto>> RecordAsync(Guid shiftId, RecordCashRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<CashMovementDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([shiftId], ct);
            var shift = await ShiftAsync(shiftId, ct);
            if (shift.IsFailure)
            {
                return shift.Error;
            }

            var reference = request.ClientReference?.Trim() ?? string.Empty;
            if ((await store.ListCashMovementsAsync(shiftId, ct)).FirstOrDefault(m => m.ClientReference == reference) is { } before)
            {
                return before.ToDto();
            }

            var code = (request.ReasonCode ?? string.Empty).Trim().ToUpperInvariant();
            if (await store.GetCashReasonAsync(code, ct) is not { IsActive: true } reason)
            {
                return PosErrors.CashReasonNotFound(code);
            }

            var movement = CashMovement.Record(shift.Value, reason, reference, request.Amount, request.Note);
            if (movement.IsFailure)
            {
                return movement.Error;
            }

            store.Add(movement.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return movement.Value.ToDto();
        }, cancellationToken);

    public Task<Result<CashMovementDto>> VoidAsync(Guid shiftId, Guid id, VoidSaleRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<CashMovementDto>(async ct =>
        {
            await unitOfWork.LockAsync<Shift>([shiftId], ct);
            var shift = await ShiftAsync(shiftId, ct);
            if (shift.IsFailure)
            {
                return shift.Error;
            }

            if (await store.GetCashMovementAsync(id, ct) is not { } movement || movement.ShiftId != shiftId)
            {
                return PosErrors.CashMovementNotFound(id);
            }

            var voided = movement.Void(shift.Value, request.Reason);
            if (voided.IsFailure)
            {
                return voided.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return movement.ToDto();
        }, cancellationToken);

    /// <summary>Tracked, and one this user may work on.</summary>
    private async Task<Result<Shift>> ShiftAsync(Guid id, CancellationToken ct)
    {
        if (await store.GetShiftAsync(id, true, ct) is not { } shift)
        {
            return PosErrors.ShiftNotFound(id);
        }

        return shift.IsOf(currentUser.UserName) || currentUser.HasPermission(PosService.AllShifts) ? shift : PosErrors.ShiftNotYours(shift.Number);
    }
}
