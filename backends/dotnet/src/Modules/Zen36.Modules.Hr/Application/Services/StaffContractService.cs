using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Contracts, renewals and probation.</summary>
public sealed class StaffContractService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, LeaveService leave, IClock clock, ICurrentUser user, IOptionsMonitor<HrOptions> options)
{
    private string Me => user.UserName ?? string.Empty;

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.ToOffset(options.CurrentValue.UtcOffset).DateTime);

    public async Task<StaffContractsDto> ListAsync(string? employeeCode, CancellationToken ct)
    {
        var code = employeeCode?.Trim().ToUpperInvariant();
        var staff = (await store.ListEmployeesAsync(ct)).Where(e => string.IsNullOrEmpty(code) || e.Code == code).ToList();
        var byPerson = (await records.ListAsync<StaffContract>(c => string.IsNullOrEmpty(code) || c.EmployeeCode == code, ct)).ToLookup(c => c.EmployeeId);
        var files = (await records.ListAsync<ContractFile>(f => f.ContractId != null, ct)).ToLookup(f => f.ContractId!.Value);
        var rows = staff.SelectMany(e => Rows(e, [.. byPerson[e.Id]], files)).OrderByDescending(c => c.StartsOn).ThenByDescending(c => c.Number, StringComparer.Ordinal);
        var without = staff.Where(e => (e.ExitDate is null || e.ExitDate >= Today) && !byPerson[e.Id].Any(c => c.Counts)).Select(e => new StaffWithoutContractDto(e.Code, e.Name, e.HireDate));
        return new([.. rows], [.. without], options.CurrentValue.RemindDays, options.CurrentValue.MostProbationMonths);
    }

    public async Task<Result<StaffContractDto>> AddAsync(AddStaffContractRequest r, CancellationToken ct) => await WithAsync(r.EmployeeCode, async (employee, all, inner) =>
    {
        var number = $"CON-{await unitOfWork.NextNumberAsync("CON", inner):D6}";
        var made = StaffContract.Create(number, employee, Latest(all), r.Kind, r.StartsOn, r.EndsOn, r.ProbationEndsOn, r.Note, options.CurrentValue.MostProbationMonths);
        if (made.IsSuccess)
        {
            records.Add(made.Value);
        }

        return made;
    }, ct);

    public Task<Result<StaffContractDto>> ChangeAsync(Guid id, ChangeStaffContractRequest r, CancellationToken ct) => WithLatestAsync(id, (c, employee, before) =>
        c.Change(employee, before, r.Kind, r.StartsOn, r.EndsOn, r.ProbationEndsOn, r.Note, options.CurrentValue.MostProbationMonths), ct);

    public Task<Result<StaffContractDto>> ConfirmAsync(Guid id, ConfirmStaffContractRequest r, CancellationToken ct) =>
        WithLatestAsync(id, (c, _, _) => c.Confirm(r.ConfirmedOn, Me, Today), ct);

    public Task<Result<StaffContractDto>> CancelAsync(Guid id, CancelRecordRequest r, CancellationToken ct) => WithLatestAsync(id, (c, _, _) => c.Cancel(r.Reason, Me, clock.UtcNow), ct);

    /// <summary>What somebody has to decide on: how a probation went, and what comes after a contract. Not for who leaves anyway.</summary>
    internal async Task<IReadOnlyList<(StaffContract Contract, DateOnly Due, bool Probation)>> ToDecideAsync(DateOnly today, CancellationToken ct)
    {
        var horizon = today.AddDays(options.CurrentValue.RemindDays);
        var staff = (await store.ListEmployeesAsync(ct)).Where(e => e.ExitDate is null).Select(e => e.Id).ToHashSet();
        var due = new List<(StaffContract, DateOnly, bool)>();
        foreach (var person in (await records.ListAsync<StaffContract>(c => c.CancelledAt == null, ct)).Where(c => staff.Contains(c.EmployeeId)).GroupBy(c => c.EmployeeId))
        {
            var latest = Latest(person)!;
            if (latest.EndsOn is { } end && end <= horizon)
            {
                due.Add((latest, end, false));
            }

            if (latest.WaitsForConfirmation && latest.ProbationEndsOn <= horizon)
            {
                due.Add((latest, latest.ProbationEndsOn!.Value, true));
            }
        }

        return due;
    }

    private static StaffContract? Latest(IEnumerable<StaffContract> all) => all.Where(c => c.Counts).MaxBy(c => c.StartsOn);

    private IEnumerable<StaffContractDto> Rows(Employee e, IReadOnlyList<StaffContract> all, ILookup<Guid, ContractFile> files)
    {
        var today = Today;
        var latest = Latest(all);
        foreach (var c in all)
        {
            var next = c.Counts ? all.Where(n => n.Counts && n.StartsOn > c.StartsOn).MinBy(n => n.StartsOn) : null;
            var state = c.State(next, e.ExitDate, today);
            yield return new(
                c.Id, c.Number, c.EmployeeCode, e.Name, c.Kind, c.StartsOn, c.EndsOn, c.LastDay(next, e.ExitDate), c.ProbationEndsOn, c.ConfirmedOn, c.ConfirmedBy, c.Note, state, c == latest,
                c == latest && state == StaffContractState.Ended && (e.ExitDate is null || e.ExitDate >= today), c.CreatedBy, c.CancelledAt, c.CancelledBy, c.CancelReason,
                [.. files[c.Id].OrderBy(f => f.CreatedAt).Select(ContractFileService.Dto)]);
        }
    }

    private async Task<Result<StaffContractDto>> WithLatestAsync(Guid id, Func<StaffContract, Employee, StaffContract?, Result> work, CancellationToken ct)
    {
        var code = (await records.ListAsync<StaffContract>(c => c.Id == id, ct)).SingleOrDefault()?.EmployeeCode;
        return code is null ? HrErrors.NotFound("The contract") : await WithAsync(code, (employee, all, _) =>
        {
            var contract = all.Single(c => c.Id == id);
            if (contract.Counts && contract != Latest(all))
            {
                return Task.FromResult<Result<StaffContract>>(HrErrors.ContractClosed(contract.Number));
            }

            var done = work(contract, employee, Latest(all.Where(c => c.Id != id)));
            return Task.FromResult<Result<StaffContract>>(done.IsFailure ? done.Error : contract);
        }, ct);
    }

    private Task<Result<StaffContractDto>> WithAsync(string? employeeCode, Func<Employee, IReadOnlyList<StaffContract>, CancellationToken, Task<Result<StaffContract>>> work, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<StaffContractDto>(async inner =>
        {
            var code = (employeeCode ?? string.Empty).Trim().ToUpperInvariant();
            if (await store.GetEmployeeAsync(code, true, inner) is not { } employee)
            {
                return HrErrors.EmployeeNotFound(code);
            }

            if ((await leave.MeAsync(inner))?.Id == employee.Id)
            {
                return HrErrors.OwnRecord;
            }

            await unitOfWork.LockAsync<Employee>([employee.Id], inner); // one at a time per person
            var all = await records.ListAsync<StaffContract>(c => c.EmployeeId == employee.Id, inner);
            var done = await work(employee, all, inner);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(inner);
            var files = (await records.ListAsync<ContractFile>(f => f.ContractId == done.Value.Id, inner)).ToLookup(f => f.ContractId!.Value);
            return Rows(employee, all.Contains(done.Value) ? all : [.. all, done.Value], files).Single(c => c.Id == done.Value.Id);
        }, ct);
}
