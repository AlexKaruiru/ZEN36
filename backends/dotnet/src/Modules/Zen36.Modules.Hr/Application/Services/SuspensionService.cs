using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Suspensions. Payroll (<see cref="AttendanceService.PayDaysAsync"/>), the clock and <see cref="StaffSignInGate"/> go by them.</summary>
// Not yet: paying back what was withheld when nothing is found (a fixed pay item does it by hand).
public sealed class SuspensionService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, LeaveService leave, IClock clock, ICurrentUser user, IOptionsMonitor<HrOptions> options)
{
    private string Me => user.UserName ?? string.Empty;

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.ToOffset(options.CurrentValue.UtcOffset).DateTime);

    public async Task<IReadOnlyList<SuspensionRowDto>> ListAsync(CancellationToken ct) =>
        [.. (await records.ListAsync<Suspension>(null, ct)).OrderByDescending(s => s.FromDate).ThenByDescending(s => s.Number, StringComparer.Ordinal).Select(s => new SuspensionRowDto(
            s.Id, s.Number, s.EmployeeCode, s.EmployeeName, s.FromDate, s.ExpectedUntil, s.EndedOn, s.PayPercent, s.State(Today), s.Outcome))];

    public async Task<Result<SuspensionDto>> GetAsync(Guid id, CancellationToken ct) =>
        (await records.ListAsync<Suspension>(s => s.Id == id, ct)).SingleOrDefault() is { } s ? await ToDtoAsync(s, ct) : HrErrors.NotFound("The suspension");

    public Task<Result<SuspensionDto>> SuspendAsync(SuspendRequest r, CancellationToken ct) => unitOfWork.InTransactionAsync<SuspensionDto>(async inner =>
    {
        var code = (r.EmployeeCode ?? string.Empty).Trim().ToUpperInvariant();
        if (await store.GetEmployeeAsync(code, false, inner) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        if ((await leave.MeAsync(inner))?.Id == employee.Id)
        {
            return HrErrors.OwnRecord;
        }

        await unitOfWork.LockAsync<Employee>([employee.Id], inner);
        var number = $"SUS-{await unitOfWork.NextNumberAsync("SUS", inner):D6}";
        var others = await records.ListAsync<Suspension>(s => s.EmployeeId == employee.Id, inner);
        var made = Suspension.Create(number, employee, others, r.FromDate, r.ExpectedUntil, r.PayPercent, r.CloseSignIn, r.Reason);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value);
        await unitOfWork.SaveChangesAsync(inner);
        return await ToDtoAsync(made.Value, inner);
    }, ct);

    public Task<Result<SuspensionDto>> ChangeAsync(Guid id, ChangeSuspensionRequest r, CancellationToken ct) => WithAsync(id, async (s, inner) =>
        r.PayPercent != s.PayPercent && (await MonthsAsync(s, inner)).Any(m => m.Counted) ? HrErrors.SuspensionPayFixed : s.Change(r.ExpectedUntil, r.PayPercent, r.CloseSignIn, r.Reason), ct);

    public Task<Result<SuspensionDto>> EndAsync(Guid id, EndSuspensionRequest r, CancellationToken ct) =>
        WithAsync(id, (s, _) => Task.FromResult(s.End(r.EndedOn, r.Outcome, r.Note, Me, Today, clock.UtcNow)), ct);

    public Task<Result<SuspensionDto>> CancelAsync(Guid id, CancelRecordRequest r, CancellationToken ct) =>
        WithAsync(id, (s, _) => Task.FromResult(s.Cancel(r.Reason, Me, clock.UtcNow)), ct);

    /// <summary>The payslips made for its months. A month can have none cut: its payroll was made first.</summary>
    private async Task<IReadOnlyList<SuspensionMonthDto>> MonthsAsync(Suspension s, CancellationToken ct)
    {
        var first = new DateOnly(s.FromDate.Year, s.FromDate.Month, 1);
        return [.. (await store.ListRunsOfAsync(s.EmployeeId, ct)).Where(r => r.Status != ApprovalStatus.Rejected && r.Period >= first && (s.EndedOn is null || r.Period <= s.EndedOn))
            .OrderBy(r => r.Period).ThenBy(r => r.Number, StringComparer.Ordinal).SelectMany(r => r.Payslips.Where(p => p.EmployeeId == s.EmployeeId).Select(p => new SuspensionMonthDto(
                r.Period, r.Number, p.SuspendedDays,
                p.SuspendedDays == 0 ? 0 : decimal.Round(p.FullBasic!.Value * p.SuspendedDays / p.WorkingDays, options.CurrentValue.AmountDecimals, MidpointRounding.AwayFromZero),
                r.CreatedAt >= s.CreatedAt)))];
    }

    private async Task<SuspensionDto> ToDtoAsync(Suspension s, CancellationToken ct) => new(
        s.Id, s.Number, s.EmployeeCode, s.EmployeeName, s.FromDate, s.ExpectedUntil, s.EndedOn, s.PayPercent, s.CloseSignIn, s.Reason, s.State(Today), s.Outcome, s.EndNote,
        await MonthsAsync(s, ct), s.CreatedBy, s.EndedAt, s.EndedBy, s.CancelledAt, s.CancelledBy, s.CancelReason);

    private Task<Result<SuspensionDto>> WithAsync(Guid id, Func<Suspension, CancellationToken, Task<Result>> work, CancellationToken ct) => unitOfWork.InTransactionAsync<SuspensionDto>(async inner =>
    {
        await unitOfWork.LockAsync<Suspension>([id], inner);
        if ((await records.ListAsync<Suspension>(s => s.Id == id, inner)).SingleOrDefault() is not { } s)
        {
            return HrErrors.NotFound("The suspension");
        }

        if ((await leave.MeAsync(inner))?.Id == s.EmployeeId)
        {
            return HrErrors.OwnRecord;
        }

        var done = await work(s, inner);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(inner);
        return await ToDtoAsync(s, inner);
    }, ct);
}
