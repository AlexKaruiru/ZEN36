using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class FiscalPeriodService(
    IFiscalPeriodRepository periods,
    ILedgerUnitOfWork unitOfWork,
    IValidator<CreateFiscalPeriodRequest> validator) : IFiscalPeriodService
{
    public async Task<IReadOnlyList<FiscalPeriodDto>> ListAsync(CancellationToken cancellationToken) =>
        (await periods.ListAsync(cancellationToken)).Select(p => p.ToDto()).ToList();

    public async Task<Result<FiscalPeriodDto>> CreateAsync(CreateFiscalPeriodRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = FiscalPeriod.Create(request.Code, request.StartDate, request.EndDate);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var period = created.Value;
        if (await periods.CodeExistsAsync(period.Code, cancellationToken))
        {
            return LedgerErrors.PeriodCodeTaken(period.Code);
        }

        // Friendly check; the database exclusion constraint is the real guard against concurrent creates.
        var overlap = await periods.FindOverlappingAsync(period.StartDate, period.EndDate, cancellationToken);
        if (overlap is not null)
        {
            return LedgerErrors.PeriodOverlaps(overlap.Code);
        }

        periods.Add(period);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? period.ToDto() : LedgerErrors.PeriodSavedConcurrently;
    }

    public Task<Result<FiscalPeriodDto>> CloseAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, p => p.Close(), cancellationToken);

    // TODO(auth): reopening closed books should need a separate permission once roles exist (plan.md §14).
    public Task<Result<FiscalPeriodDto>> ReopenAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeAsync(id, p => p.Reopen(), cancellationToken);

    private Task<Result<FiscalPeriodDto>> ChangeAsync(Guid id, Func<FiscalPeriod, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<FiscalPeriodDto>(
            async ct =>
            {
                var period = await periods.GetForUpdateAsync(id, ct);
                if (period is null)
                {
                    return LedgerErrors.PeriodNotFound;
                }

                var result = change(period);
                if (result.IsFailure)
                {
                    return result.Error;
                }

                await unitOfWork.SaveChangesAsync(ct);
                return period.ToDto();
            },
            cancellationToken);
}
