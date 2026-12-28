using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Application.Services;
using Zen36.Modules.Hr.Domain;
using Zen36.Modules.Hr.Infrastructure.Repositories.Ef;
using Zen36.Modules.Hr.Infrastructure;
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
        "hr.payroll.run", "hr.payroll.approve",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(PayrollRun.RecordType),
        Setting.Account("Hr:SalariesExpenseAccountCode", "Expense"), Setting.Account("Hr:NetPayAccountCode", "Liability"),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<PayrollRun>("hr.payroll.approve", "/hr/payroll-runs/:id", PayrollRun.RecordType, r => r.Number),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<HrDbContext>(configuration);
        services.Configure<HrOptions>(configuration.GetSection(HrOptions.SectionName));

        services.AddScoped<IHrRepository, EfHrRepository>();
        services.AddScoped<IHrUnitOfWork, EfHrUnitOfWork>();
        services.AddScoped<Contracts.IStaffDirectory, EfStaffDirectory>();
        services.AddScoped<IHrSetupService, HrSetupService>();
        services.AddScoped<IPayrollService, PayrollService>();

        services.AddValidatorsFromAssemblyContaining<HrModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/hr/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(HrModule).Assembly, HrDbContext.SchemaName, cancellationToken);
}
