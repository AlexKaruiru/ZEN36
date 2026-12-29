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
// Not yet: bank payment file, off-cycle runs other than final pay, net pay through cash and bank.
// TODO(auth): payslips are salary data; list/get need an hr.payroll.view permission once roles exist.
public sealed class PayrollService(
    IHrRepository store,
    IHrRecords records,
    AttendanceService attendance,
    LeavingService leaving,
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
        var (employees, held) = await WhoAsync(request.Period, cancellationToken);
        var run = await CalculateAsync("PREVIEW", request, employees, cancellationToken);
        return run.IsFailure ? run.Error : run.Value.ToDto(held);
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

            var created = await CalculateAsync(number, request, (await WhoAsync(request.Period, ct)).Employees, ct);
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

    private async Task<Result<PayrollRun>> CalculateAsync(string number, CreatePayrollRunRequest request, IReadOnlyList<Employee> employees, CancellationToken ct,
        (Guid DepartureId, IReadOnlyList<PayCharge> Charges)? final = null)
    {
        if (request.Period.Day != 1 || request.Period.Year is < 2000 or > 9000)
        {
            return HrErrors.PeriodInvalid;
        }

        return PayrollRun.Create(
            number, request.Period, request.PayDate, employees, await store.ListPayItemsAsync(ct), options.CurrentValue.AmountDecimals, await attendance.PayDaysAsync(request.Period, ct), final,
            options.CurrentValue.LimitDeductions);
    }

    /// <summary>Whom a month's payroll pays, and the names of those whose pay waits. Who had it as final pay is not paid twice.</summary>
    private async Task<(IReadOnlyList<Employee> Employees, IReadOnlyList<string> Held)> WhoAsync(DateOnly period, CancellationToken ct)
    {
        var departures = await records.ListAsync<Departure>(null, ct);
        var paid = (await records.ListAsync<PayrollRun>(r => r.Period == period && r.DepartureId != null && r.Status != ApprovalStatus.Rejected, ct)).Select(r => r.DepartureId).ToHashSet();
        var held = departures.Where(d => d.Holds(period)).Select(d => d.EmployeeId).ToHashSet();
        var done = departures.Where(d => paid.Contains(d.Id)).Select(d => d.EmployeeId).ToHashSet();
        var all = await store.ListEmployeesAsync(ct);
        return ([.. all.Where(e => !held.Contains(e.Id) && !done.Contains(e.Id))], [.. all.Where(e => held.Contains(e.Id) && !done.Contains(e.Id) && e.IsActiveIn(period)).Select(e => e.Name)]);
    }

    public async Task<Result<LeavingDto>> FinalPayAsync(Guid departureId, FinalPayRequest request, CancellationToken cancellationToken)
    {
        var accounts = await AccountsAsync(cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        return await unitOfWork.InTransactionAsync<LeavingDto>(async ct =>
        {
            await unitOfWork.LockAsync<Departure>([departureId], ct);
            if (await leaving.FindAsync(departureId, ct) is not { } departure)
            {
                return HrErrors.NotFound("The leaving record");
            }

            var own = await store.ListRunsOfAsync(departure.EmployeeId, ct);
            var months = await leaving.ToPayAsync(departure, own, ct);
            if (months.Count == 0)
            {
                return HrErrors.NothingToPay;
            }

            var charges = new Queue<PayCharge>();
            if (departure.ClearedAt is not null && departure.ChargesTotal > 0)
            {
                var account = options.CurrentValue.NotReturnedAccountCode?.Trim();
                if (string.IsNullOrEmpty(account))
                {
                    return HrErrors.ChargeAccountNotSet;
                }

                var fits = await HrSetupService.CheckAccountsAsync(chart, [(account, ["Income"])], ct);
                if (fits.IsFailure)
                {
                    return fits.Error;
                }

                // What another month's final pay took already is not taken again.
                var taken = LeavingService.Recovered(departure, own);
                foreach (var item in departure.Items.Where(i => i.State == ClearanceState.Charged).OrderBy(i => i.LineNo))
                {
                    var rest = item.Amount - Math.Min(taken, item.Amount);
                    taken -= item.Amount - rest;
                    if (rest > 0)
                    {
                        charges.Enqueue(new(item.Name, rest, account));
                    }
                }
            }

            var employee = await leaving.EmployeeAsync(departure, ct);
            foreach (var month in months)
            {
                var number = $"PAY-{await unitOfWork.NextNumberAsync("PAY", ct):D6}";
                var created = await CalculateAsync(number, new(month, request.PayDate), [employee], ct, (departure.Id, [.. charges]));
                if (created.IsFailure)
                {
                    return created.Error;
                }

                var run = created.Value;
                var took = run.Payslips.SelectMany(p => p.Lines).Where(l => l.PayItemCode == PayslipLine.ChargeCode).Sum(l => l.Amount);
                while (took > 0)
                {
                    var next = charges.Dequeue();
                    if (next.Amount > took)
                    {
                        charges = new([next with { Amount = next.Amount - took }, .. charges]);
                    }

                    took -= Math.Min(took, next.Amount);
                }

                run.ApplyApprovalPolicy(approvals, PayrollRun.RecordType, currentUser, clock.UtcNow);
                store.Add(run);
                await unitOfWork.SaveChangesAsync(ct);
                var posted = await PostIfApprovedAsync(run, ct);
                if (posted.IsFailure)
                {
                    return posted.Error;
                }
            }

            return await leaving.ToDtoAsync(departure, ct);
        }, cancellationToken);
    }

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
            // Held pay is booked when it is due: its month is often closed by then.
            run.DepartureId is null ? run.Period.AddMonths(1).AddDays(-1) : run.PayDate, run.Number, $"{(run.DepartureId is null ? "Payroll" : "Final pay")} {run.Period:yyyy-MM}",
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
