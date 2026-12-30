using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Closed after the last day of work (a setting), and during a suspension that says so. Users who are nobody in HR are left alone.</summary>
internal sealed class StaffSignInGate(IHrRecords records, IClock clock, IOptionsMonitor<HrOptions> options) : ISignInGate
{
    public async Task<bool> IsClosedAsync(string userName, CancellationToken cancellationToken)
    {
        if ((await records.ListAsync<Employee>(e => e.UserName == userName, cancellationToken)).SingleOrDefault() is not { } employee)
        {
            return false;
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.ToOffset(options.CurrentValue.UtcOffset).DateTime);
        return (options.CurrentValue.CloseSignInAfterLeaving && employee.ExitDate < today)
            || (await records.ListAsync<Suspension>(s => s.EmployeeId == employee.Id && s.CloseSignIn, cancellationToken)).Any(s => s.Covers(today));
    }
}

/// <summary>Told to HR: a contract or probation that ends, and a suspension that should be decided.</summary>
internal sealed class HrReminders(IHrRecords records, StaffContractService contracts) : IReminderSource
{
    private const int SuspensionDays = 7;

    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken) =>
    [
        .. (await contracts.ToDecideAsync(today, cancellationToken)).Select(d => new Reminder(
            d.Probation ? "hr.probation" : "hr.contract", $"{d.Contract.Id}", d.Contract.Number, d.Contract.EmployeeName, d.Due, $"/hr/employees/{d.Contract.EmployeeCode}", "hr.employees.edit")),
        .. (await records.ListAsync<Suspension>(s => s.EndedOn == null && s.CancelledAt == null && s.ExpectedUntil != null, cancellationToken))
            .Where(s => s.ExpectedUntil <= today.AddDays(SuspensionDays))
            .Select(s => new Reminder("hr.suspension", $"{s.Id}", s.Number, s.EmployeeName, s.ExpectedUntil!.Value, $"/hr/suspensions/{s.Id}", "hr.leaving.manage")),
    ];
}
