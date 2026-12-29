using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Notice, clearance, and what is then due. <see cref="PayrollService"/> makes the final pay.</summary>
public sealed class LeavingService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, LeaveService leave, IClock clock, ICurrentUser user, IOptionsMonitor<HrOptions> options)
{
    private string Me => user.UserName ?? string.Empty;

    public async Task<LeavingSetupDto> SetupAsync(CancellationToken ct) => new(
        options.CurrentValue.HoldPayOnNotice, [.. (await records.ListAsync<ClearanceCheck>(null, ct)).OrderBy(c => c.LineNo).Select(c => new ClearanceCheckDto(c.Area, c.Name))]);

    public async Task<Result<LeavingSetupDto>> SetChecksAsync(SetClearanceChecksRequest r, CancellationToken ct)
    {
        if (r.Checks is null || r.Checks.Count > 100)
        {
            return HrErrors.Invalid("Give the whole list, at most 100 lines.");
        }

        var made = r.Checks.Select((c, i) => ClearanceCheck.Create(i + 1, c.Area, c.Name)).ToList();
        if (made.FirstOrDefault(m => m.IsFailure) is { } bad)
        {
            return bad.Error;
        }

        foreach (var old in await records.ListAsync<ClearanceCheck>(null, ct))
        {
            records.Remove(old);
        }

        made.ForEach(m => records.Add(m.Value));
        await unitOfWork.SaveChangesAsync(ct);
        return await SetupAsync(ct);
    }

    public async Task<IReadOnlyList<LeavingRowDto>> ListAsync(CancellationToken ct) =>
        [.. (await records.ListAsync<Departure>(null, ct)).OrderByDescending(d => d.LastDay).ThenByDescending(d => d.Number).Select(d => new LeavingRowDto(
            d.Id, d.Number, d.EmployeeCode, d.EmployeeName, d.Reason, d.NoticeOn, d.LastDay, d.HoldFrom, State(d), d.Items.Count(i => i.State == ClearanceState.Open)))];

    public async Task<Result<LeavingDto>> GetAsync(Guid id, CancellationToken ct) => await FindAsync(id, ct) is { } d ? await ToDtoAsync(d, ct) : HrErrors.NotFound("The leaving record");

    public Task<Result<LeavingDto>> EnterAsync(EnterNoticeRequest r, CancellationToken ct) => unitOfWork.InTransactionAsync<LeavingDto>(async inner =>
    {
        var code = (r.EmployeeCode ?? string.Empty).Trim().ToUpperInvariant();
        if (await store.GetEmployeeAsync(code, true, inner) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        if (employee.HasGivenNotice)
        {
            return HrErrors.NoticeExists(employee.Name);
        }

        var number = $"LEA-{await unitOfWork.NextNumberAsync("LEA", inner):D6}";
        var checks = (await SetupAsync(inner)).Checks.Select(c => (c.Area, c.Name));
        var made = Departure.Create(number, employee, r.Reason, r.NoticeOn, r.LastDay, r.HoldFrom, r.Note, checks);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value);
        return await unitOfWork.TrySaveChangesAsync(inner) ? await ToDtoAsync(made.Value, inner) : HrErrors.NoticeExists(employee.Name);
    }, ct);

    public Task<Result<LeavingDto>> ChangeAsync(Guid id, ChangeNoticeRequest r, CancellationToken ct) => WithAsync(id, async (d, inner) =>
    {
        // Those months were paid to everybody else already: whether they wait can no longer be taken back.
        if (r.HoldFrom != d.HoldFrom && (d.HoldFrom ?? r.HoldFrom) is { } from)
        {
            var first = r.HoldFrom < from ? r.HoldFrom.Value : from;
            if ((await records.ListAsync<PayrollRun>(p => p.DepartureId == null && p.Status != ApprovalStatus.Rejected && p.Period >= first, inner)).Count > 0)
            {
                return HrErrors.HoldFixed;
            }
        }

        return d.Change(await EmployeeAsync(d, inner), r.LastDay, r.HoldFrom, r.Note);
    }, ct);

    public Task<Result<LeavingDto>> WithdrawAsync(Guid id, WithdrawNoticeRequest? r, CancellationToken ct) =>
        WithAsync(id, async (d, inner) => d.Withdraw(await EmployeeAsync(d, inner), r?.Reason, Me, clock.UtcNow), ct);

    public Task<Result<LeavingDto>> AddItemAsync(Guid id, ClearanceCheckDto r, CancellationToken ct) => WithAsync(id, (d, _) => Task.FromResult(d.AddItem(r.Area, r.Name)), ct);

    public Task<Result<LeavingDto>> DecideAsync(Guid id, Guid itemId, DecideClearanceRequest r, CancellationToken ct) =>
        WithAsync(id, (d, _) => Task.FromResult(d.Decide(itemId, r.State, r.Amount, r.Note, Me, clock.UtcNow)), ct);

    public Task<Result<LeavingDto>> ClearAsync(Guid id, CancellationToken ct) => WithAsync(id, (d, _) => Task.FromResult(d.Clear(Me, Today, clock.UtcNow)), ct);

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.ToOffset(options.CurrentValue.UtcOffset).DateTime);

    private LeavingState State(Departure d) =>
        d.WithdrawnAt is not null ? LeavingState.Withdrawn : d.ClearedAt is not null ? LeavingState.Cleared : d.LastDay < Today ? LeavingState.Clearing : LeavingState.Serving;

    internal async Task<Departure?> FindAsync(Guid id, CancellationToken ct) => (await records.ListAsync<Departure>(d => d.Id == id, ct)).SingleOrDefault();

    internal async Task<Employee> EmployeeAsync(Departure d, CancellationToken ct) => (await store.GetEmployeeAsync(d.EmployeeCode, true, ct))!;

    /// <summary>
    /// Months held and not paid: all up to the last day once cleared; for whoever stays after all, those the others were paid
    /// for meanwhile (the next payroll has them again).
    /// </summary>
    internal async Task<IReadOnlyList<DateOnly>> ToPayAsync(Departure d, IReadOnlyList<PayrollRun> own, CancellationToken ct)
    {
        if (d.HoldFrom is not { } from || (d.ClearedAt is null && d.WithdrawnAt is null))
        {
            return [];
        }

        var paid = own.Where(r => r.Status != ApprovalStatus.Rejected).Select(r => r.Period).ToHashSet();
        if (d.WithdrawnAt is not null)
        {
            var before = DateOnly.FromDateTime(d.WithdrawnAt.Value.ToOffset(options.CurrentValue.UtcOffset).DateTime);
            var missed = await records.ListAsync<PayrollRun>(
                r => r.DepartureId == null && r.Status != ApprovalStatus.Rejected && r.Period >= from && r.Period <= before && r.CreatedAt <= d.WithdrawnAt, ct);
            return [.. missed.Select(r => r.Period).Where(p => !paid.Contains(p)).Order()];
        }

        var months = new List<DateOnly>();
        for (var month = from; month <= d.LastDay; month = month.AddMonths(1))
        {
            if (!paid.Contains(month))
            {
                months.Add(month);
            }
        }

        return months;
    }

    internal static decimal Recovered(Departure d, IReadOnlyList<PayrollRun> own) => own.Where(r => r.DepartureId == d.Id && r.Status != ApprovalStatus.Rejected)
        .SelectMany(r => r.Payslips).SelectMany(p => p.Lines).Where(l => l.PayItemCode == PayslipLine.ChargeCode).Sum(l => l.Amount);

    internal async Task<LeavingDto> ToDtoAsync(Departure d, CancellationToken ct)
    {
        var own = await store.ListRunsOfAsync(d.EmployeeId, ct);
        var recovered = Recovered(d, own);
        var toPay = await ToPayAsync(d, own, ct);
        return new(
            d.Id, d.Number, d.EmployeeCode, d.EmployeeName, d.Reason, d.NoticeOn, d.LastDay, d.HoldFrom, d.Note, State(d),
            [.. d.Items.OrderBy(i => i.LineNo).Select(i => new ClearanceItemDto(i.Id, i.Area, i.Name, i.State, i.Amount, i.Note, i.DecidedBy, i.DecidedAt))],
            d.ChargesTotal, recovered, d.ClearedAt is not null && toPay.Count == 0 ? d.ChargesTotal - recovered : 0, toPay,
            [.. own.Where(r => r.DepartureId == d.Id).OrderBy(r => r.Number).Select(r => new FinalRunDto(r.Id, r.Number, r.Period, r.Status, r.IsPosted, r.NetTotal))],
            d.CreatedBy, d.ClearedAt, d.ClearedBy, d.WithdrawnAt, d.WithdrawnBy, d.WithdrawReason);
    }

    private Task<Result<LeavingDto>> WithAsync(Guid id, Func<Departure, CancellationToken, Task<Result>> work, CancellationToken ct) => unitOfWork.InTransactionAsync<LeavingDto>(async inner =>
    {
        await unitOfWork.LockAsync<Departure>([id], inner);
        if (await FindAsync(id, inner) is not { } d)
        {
            return HrErrors.NotFound("The leaving record");
        }

        if ((await leave.MeAsync(inner))?.Id == d.EmployeeId)
        {
            return HrErrors.OwnLeaving;
        }

        var done = await work(d, inner);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(inner);
        return await ToDtoAsync(d, inner);
    }, ct);
}
