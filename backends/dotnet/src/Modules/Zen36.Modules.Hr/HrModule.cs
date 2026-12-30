using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Application.Services;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Hr.Infrastructure;
using Zen36.Modules.Hr.Infrastructure.Repositories.Ef;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Hr;

/// <summary>Registers HR and payroll (licence code "hr"). Needs the Ledger ("fin").</summary>
public sealed class HrModule : IModule
{
    public string Code => "hr";

    public string Name => "HR and payroll";

    /// <summary>Same as modules/hr.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "hr.employees.view", "hr.employees.edit", "hr.pay_items.edit", "hr.payroll.view",
        "hr.payroll.run", "hr.payroll.approve", "hr.leave.request", "hr.leave.view", "hr.leave.manage", "hr.leave.approve",
        "hr.attendance.clock", "hr.attendance.view", "hr.attendance.manage", "hr.attendance.screen",
        "hr.leaving.view", "hr.leaving.manage", "hr.leaving.clear",
    ];

    private static readonly ClockWithOptions ClockWith = new();

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(PayrollRun.RecordType), Setting.Approval(LeaveRequest.RecordType),
        Setting.Account("Hr:SalariesExpenseAccountCode", "Expense"), Setting.Account("Hr:NetPayAccountCode", "Liability"),
        Setting.Flag("Hr:ClockWith:Scan", ClockWith.Scan), Setting.Flag("Hr:ClockWith:AtPlace", ClockWith.AtPlace), Setting.Flag("Hr:ClockWith:Remote", ClockWith.Remote),
        Setting.Flag("Hr:ClockWith:App", ClockWith.App), Setting.Flag("Hr:ClockWith:Pin", ClockWith.Pin), Setting.Flag("Hr:ClockWith:Biometric", ClockWith.Biometric),
        Setting.Flag("Hr:ClockWith:Card", ClockWith.Card), Setting.Flag("Hr:ClockWith:Ussd", ClockWith.Ussd),
        Setting.Flag("Hr:PayOnlyDaysEmployed", true), Setting.Flag("Hr:DeductUnpaidLeave", true), Setting.Flag("Hr:DeductAbsence", false),
        Setting.Flag("Hr:HoldPayOnNotice", false), Setting.Account("Hr:NotReturnedAccountCode", "Income"), Setting.Flag("Hr:LimitDeductions", true),
        Setting.Flag("Hr:CloseSignInAfterLeaving", true), Setting.Number("Hr:RemindDays", new HrOptions().RemindDays, 0, 366),
        Setting.Number("Hr:MostProbationMonths", new HrOptions().MostProbationMonths, 0, 60),
        Setting.Number("Hr:LateAfterMinutes", new HrOptions().LateAfterMinutes, 0, 240),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<PayrollRun>("hr.payroll.approve", "/hr/payroll-runs/:id", PayrollRun.RecordType, r => r.Number, amount: r => (r.NetTotal, null)),
        ApprovalNotice.For<LeaveRequest>("hr.leave.approve", "/hr/leave/:id", LeaveRequest.RecordType, r => r.Number, about: r => r.EmployeeName, waits: r => r.CancelledAt is null),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<HrDbContext>(configuration);
        services.ConfigureLive<HrOptions>(configuration.GetSection(HrOptions.SectionName));

        services.AddScoped<IHrRepository, EfHrRepository>();
        services.AddScoped<IHrUnitOfWork, EfHrUnitOfWork>();
        services.AddScoped<Contracts.IStaffDirectory, EfStaffDirectory>();
        services.AddScoped<IHrSetupService, HrSetupService>();
        services.AddScoped<IImportTarget>(sp => new ImportTarget<CreateEmployeeRequest>("employees", sp.GetRequiredService<IHrSetupService>().ImportEmployeesAsync));
        services.AddScoped<LeavingService>();
        services.AddScoped<StaffContractService>();
        services.AddScoped<ContractFileService>();
        services.AddSingleton<IContractFileStore, ContractFileStore>();
        services.AddScoped<SuspensionService>();
        services.AddScoped<ISignInGate, StaffSignInGate>();
        services.AddScoped<IReminderSource, HrReminders>();
        services.AddScoped<IPayrollService, PayrollService>();
        services.AddScoped<PayrollReturnsService>();
        services.AddScoped<Zen36.SharedKernel.Payroll.IPayrollTaxSource, PayrollTaxSource>();
        services.AddScoped<IHrRecords, EfHrRecords>();
        services.AddScoped<WorkWeekService>();
        services.AddScoped<LeaveService>();
        services.AddScoped<ClockService>();
        services.AddScoped<ClockSetupService>();
        services.AddScoped<AttendanceService>();

        services.AddValidatorsFromAssemblyContaining<HrModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/hr/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(HrModule).Assembly, HrDbContext.SchemaName, cancellationToken);
}
