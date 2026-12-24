using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>
/// Monthly payroll: preview, create (payslips calculated and frozen), approve → one journal dated the period end
/// (idempotency key per run, so a retry after a lost save returns the same journal).
/// </summary>
// Not yet: payslip PDFs and e-mail, bank payment file, statutory returns, off-cycle runs, net pay through cash and bank.
// TODO(auth): payslips are salary data; list/get need an hr.payroll.view permission once roles exist.
public sealed class PayrollService(
    IHrRepository store,
    IPostingService posting,
    IChartOfAccounts chart,
    IHrUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<HrOptions> options) : IPayrollService
{
    public const string SourceModule = "hr";

    public async Task<Result<PayrollRunDto>> PreviewAsync(CreatePayrollRunRequest request, CancellationToken cancellationToken)
    {
        var run = await CalculateAsync("PREVIEW", request, cancellationToken);
        return run.IsFailure ? run.Error : run.Value.ToDto();
    }

    public async Task<IReadOnlyList<PayrollRunDto>> ListAsync(CancellationToken cancellationToken) =>
        (await store.ListRunsAsync(cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<IReadOnlyList<EmployeePayslipDto>>> ListPayslipsAsync(string employeeCode, CancellationToken cancellationToken)
    {
        var code = (employeeCode ?? string.Empty).Trim().ToUpperInvariant();
        if (await store.GetEmployeeAsync(code, false, cancellationToken) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        return (await store.ListRunsOfAsync(employee.Id, cancellationToken))
            .SelectMany(r => r.Payslips.Where(p => p.EmployeeId == employee.Id)
                .Select(p => new EmployeePayslipDto(r.Id, r.Number, r.Period, r.PayDate, r.JournalId, r.Status, p.ToDto())))
            .ToList();
    }

    public async Task<Result<PayrollRunDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetRunAsync(id, false, cancellationToken) is { } r ? r.ToDto() : HrErrors.RunNotFound(id);

    public async Task<Result<PayrollRunDto>> CreateAsync(CreatePayrollRunRequest request, CancellationToken cancellationToken)
    {
        var accounts = await AccountsAsync(cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        return await unitOfWork.InTransactionAsync<PayrollRunDto>(async ct =>
        {
            // The counter row lock serialises run creation, so two users cannot both create the same month.
            var number = $"PAY-{await unitOfWork.NextNumberAsync("PAY", ct):D6}";
            if (await store.RunExistsAsync(request.Period, ct))
            {
                return HrErrors.RunExists(request.Period);
            }

            var created = await CalculateAsync(number, request, ct);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var run = created.Value;
            run.ApplyApprovalPolicy(approvals, PayrollRun.RecordType, currentUser, clock.UtcNow);
            store.Add(run);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(run, ct);
            return posted.IsFailure ? posted.Error : run.ToDto();
        }, cancellationToken);
    }

    public Task<Result<PayrollRunDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (run, ct) =>
        {
            var approved = run.Approve(currentUser, request?.Remarks, clock.UtcNow);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(run, ct);
        }, cancellationToken);

    public Task<Result<PayrollRunDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (run, ct) =>
        {
            var rejected = run.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<PayrollRunDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (run, ct) =>
            run.ReadyToPost ? PostIfApprovedAsync(run, ct) : Task.FromResult<Result>(HrErrors.NotPostable(run.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? HrErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    private async Task<Result<PayrollRun>> CalculateAsync(string number, CreatePayrollRunRequest request, CancellationToken ct) =>
        PayrollRun.Create(
            number, request.Period, request.PayDate, await store.ListEmployeesAsync(ct), await store.ListPayItemsAsync(ct), options.CurrentValue.AmountDecimals);

    private async Task<Result<(string Salaries, string NetPay)>> AccountsAsync(CancellationToken ct)
    {
        var salaries = options.CurrentValue.SalariesExpenseAccountCode?.Trim();
        var netPay = options.CurrentValue.NetPayAccountCode?.Trim();
        if (string.IsNullOrEmpty(salaries) || string.IsNullOrEmpty(netPay))
        {
            return HrErrors.PayrollAccountsNotSet;
        }

        var checkedAccounts = await HrSetupService.CheckAccountsAsync(chart, [(salaries, ["Expense"]), (netPay, ["Liability"])], ct);
        return checkedAccounts.IsFailure ? checkedAccounts.Error : (salaries, netPay);
    }

    private async Task<Result> PostIfApprovedAsync(PayrollRun run, CancellationToken ct)
    {
        if (!run.ReadyToPost)
        {
            return Result.Success();
        }

        var accounts = await AccountsAsync(ct);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        var command = new PostJournalCommand(
            run.Period.AddMonths(1).AddDays(-1), run.Number, $"Payroll {run.Period:yyyy-MM}",
            run.JournalLines(accounts.Value.Salaries, accounts.Value.NetPay).Select(l => new PostingLine(l.Account, l.Debit, l.Credit)).ToList(),
            SourceModule, $"hr:{PayrollRun.RecordType}:{run.Id:N}");
        var journal = await posting.PostAsync(command, ct);
        if (journal.IsFailure)
        {
            run.MarkPostingFailed(journal.Error.Message);
        }
        else
        {
            var marked = run.MarkPosted(journal.Value.JournalId);
            if (marked.IsFailure)
            {
                return marked;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private Task<Result<PayrollRunDto>> WithLockedAsync(Guid id, Func<PayrollRun, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<PayrollRunDto>(async ct =>
        {
            await unitOfWork.LockAsync<PayrollRun>([id], ct);
            var run = await store.GetRunAsync(id, true, ct);
            if (run is null)
            {
                return HrErrors.RunNotFound(id);
            }

            var done = await work(run, ct);
            return done.IsFailure ? done.Error : run.ToDto();
        }, cancellationToken);
}
