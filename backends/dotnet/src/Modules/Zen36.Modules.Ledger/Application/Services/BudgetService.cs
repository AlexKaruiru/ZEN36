using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject/return should also need a permission once roles exist.
// Not yet: budget by cost centre/department (needs dimensions on journal lines), commitments (open POs) in
// "available", hard posting control (block journals over budget), copy budget from last year's actuals. See STATE.md.
public sealed class BudgetService(
    IBudgetRepository budgets,
    IAccountRepository accounts,
    ICurrencyRepository currencies,
    IActualsQuery actuals,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreateBudgetRequest> createValidator,
    IValidator<UpdateBudgetRequest> updateValidator) : IBudgetAdminService, IBudgetService
{
    public async Task<IReadOnlyList<BudgetDto>> ListAsync(CancellationToken cancellationToken) =>
        (await budgets.ListAsync(cancellationToken)).Select(b => b.ToDto()).ToList();

    public async Task<Result<BudgetDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await budgets.GetAsync(Normalize(code), false, cancellationToken) is { } b ? b.ToDto() : LedgerErrors.BudgetNotFound(code);

    public async Task<Result<BudgetDto>> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var specs = await ToSpecsAsync(request.Lines, request.Months, cancellationToken);
        if (specs.IsFailure)
        {
            return specs.Error;
        }

        var created = Budget.Create(request.Code, request.Name, request.StartMonth, request.Months, specs.Value);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var budget = created.Value;
        if (await budgets.CodeExistsAsync(budget.Code, cancellationToken))
        {
            return LedgerErrors.BudgetCodeTaken(budget.Code);
        }

        budget.ApplyApprovalPolicy(approvals, Budget.RecordType, currentUser, clock.UtcNow);
        budgets.Add(budget);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? budget.ToDto() : LedgerErrors.BudgetCodeTaken(budget.Code);
    }

    public async Task<Result<BudgetDto>> UpdateAsync(string code, UpdateBudgetRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var budget = await budgets.GetAsync(Normalize(code), true, cancellationToken);
        if (budget is null)
        {
            return LedgerErrors.BudgetNotFound(code);
        }

        var specs = await ToSpecsAsync(request.Lines, budget.Months, cancellationToken);
        if (specs.IsFailure)
        {
            return specs.Error;
        }

        var updated = budget.Update(request.Name, specs.Value);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        budget.ApplyApprovalPolicy(approvals, Budget.RecordType, currentUser, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return budget.ToDto();
    }

    public Task<Result<BudgetDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, b => b.Approve(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<BudgetDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, b => b.Reject(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<BudgetDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, b => b.Return(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    /// <summary>Budget vs actual per budgeted account over [from, to] (default: the whole budget).</summary>
    public async Task<Result<BudgetVsActualDto>> VsActualAsync(string code, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var budget = await budgets.GetAsync(Normalize(code), false, cancellationToken);
        if (budget is null)
        {
            return LedgerErrors.BudgetNotFound(code);
        }

        var start = from ?? budget.StartMonth;
        var end = to ?? budget.EndDate;
        if (start > end)
        {
            return LedgerErrors.BudgetRangeInvalid;
        }

        var codes = budget.Lines.Select(l => l.AccountCode).Distinct().ToList();
        var found = await accounts.GetByCodesAsync(codes, cancellationToken);
        var totals = await actuals.TotalsAsync(found.Select(a => a.Id).ToList(), start, end, cancellationToken);

        var rows = found
            .OrderBy(a => a.Code)
            .Select(a =>
            {
                var planned = budget.AmountFor(a.Code, start, end);
                var (debit, credit) = totals.GetValueOrDefault(a.Id);
                var actual = Actuals.Natural(a.Type, debit, credit);
                decimal? used = planned == 0 ? null : decimal.Round(actual / planned * 100, 2, MidpointRounding.AwayFromZero);
                return new BudgetVsActualRowDto(a.Code, a.Name, a.Type, planned, actual, planned - actual, used);
            })
            .ToList();

        return new BudgetVsActualDto(budget.Code, budget.Status, start, end, rows);
    }

    public async Task<Result<BudgetAvailability>> AvailableAsync(string budgetCode, string accountCode, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (from > to)
        {
            return LedgerErrors.BudgetRangeInvalid;
        }

        var budget = await budgets.GetAsync(Normalize(budgetCode), false, cancellationToken);
        if (budget is null)
        {
            return LedgerErrors.BudgetNotFound(budgetCode);
        }

        if (budget.Status != ApprovalStatus.Approved)
        {
            return LedgerErrors.BudgetNotApproved(budget.Code);
        }

        var account = (await accounts.GetByCodesAsync([accountCode.Trim()], cancellationToken)).FirstOrDefault();
        if (account is null)
        {
            return LedgerErrors.AccountNotFound(accountCode);
        }

        var planned = budget.AmountFor(account.Code, from, to);
        var (debit, credit) = (await actuals.TotalsAsync([account.Id], from, to, cancellationToken)).GetValueOrDefault(account.Id);
        var actual = Actuals.Natural(account.Type, debit, credit);
        return new BudgetAvailability(budget.Code, account.Code, from, to, planned, actual, planned - actual);
    }

    private async Task<Result<IReadOnlyList<BudgetLineSpec>>> ToSpecsAsync(IReadOnlyList<BudgetLineRequest> lines, int months, CancellationToken cancellationToken)
    {
        var codes = lines.Select(l => l.AccountCode.Trim()).Distinct().ToList();
        var found = (await accounts.GetByCodesAsync(codes, cancellationToken)).Select(a => a.Code).ToHashSet();
        var missing = codes.FirstOrDefault(c => !found.Contains(c));
        if (missing is not null)
        {
            return LedgerErrors.AccountNotFound(missing);
        }

        var decimals = (await currencies.GetBaseAsync(cancellationToken))?.DecimalPlaces ?? 2;
        if (months is < 1 or > Budget.MaxMonths)
        {
            return LedgerErrors.BudgetPeriodInvalid;
        }

        return lines
            .Select(l => new BudgetLineSpec(l.AccountCode, l.Amounts ?? Budget.Spread(l.Total ?? 0, months, decimals)))
            .ToList();
    }

    private async Task<Result<BudgetDto>> DecideAsync(string code, Func<Budget, Result> decide, CancellationToken cancellationToken)
    {
        var budget = await budgets.GetAsync(Normalize(code), true, cancellationToken);
        if (budget is null)
        {
            return LedgerErrors.BudgetNotFound(code);
        }

        var decided = decide(budget);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return budget.ToDto();
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
