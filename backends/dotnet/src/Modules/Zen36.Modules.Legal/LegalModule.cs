using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Application.Services;
using Zen36.Modules.Legal.Domain;
using Zen36.Modules.Legal.Infrastructure.Repositories.Ef;
using Zen36.Modules.Legal.Infrastructure;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Legal;

/// <summary>Registers Legal (licence code "legal"). Needs the Ledger ("fin") for legal fees (AP bills).</summary>
public sealed class LegalModule : IModule
{
    public string Code => "legal";

    public string Name => "Legal";

    /// <summary>Same as modules/legal.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "legal.contracts.view", "legal.contracts.manage", "legal.contracts.approve", "legal.cases.view",
        "legal.cases.manage", "legal.obligations.manage", "legal.fees.create",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(LegalContract.RecordType),
        Setting.Account("Legal:FeesExpenseAccountCode", "Expense"),
        Setting.Currency("Legal:CurrencyCode", new LegalOptions().CurrencyCode),
        Setting.Number("Legal:ReminderDays", new LegalOptions().ReminderDays, 1, 365),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<LegalContract>("legal.contracts.approve", "/legal/contracts/:id", LegalContract.RecordType, r => r.Number, about: r => r.Counterparty, amount: r => (r.Value, r.CurrencyCode)),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<LegalDbContext>(configuration);
        services.Configure<LegalOptions>(configuration.GetSection(LegalOptions.SectionName));

        services.AddScoped<ILegalRepository, EfLegalRepository>();
        services.AddScoped<ILegalUnitOfWork, EfLegalUnitOfWork>();
        services.AddScoped<ILegalService, LegalService>();
        services.AddScoped<LegalChoicesService>();
        services.AddScoped<Zen36.SharedKernel.Notifications.IReminderSource, LegalReminders>();

        services.AddValidatorsFromAssemblyContaining<LegalModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/legal/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(LegalModule).Assembly, LegalDbContext.SchemaName, cancellationToken);
}
