using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Services;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.Modules.Ledger.Infrastructure.Repositories.Ef;

namespace Zen36.Modules.Ledger;

/// <summary>Registers the Ledger (licence code "fin"). Only called when the licence enables it.</summary>
public sealed class LedgerModule : IModule
{
    public string Code => "fin";

    public string Name => "Finance and accounting";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<LedgerDbContext>(configuration);

        services.AddScoped<IAccountRepository, EfAccountRepository>();
        services.AddScoped<IJournalRepository, EfJournalRepository>();
        services.AddScoped<IFiscalPeriodRepository, EfFiscalPeriodRepository>();
        services.AddScoped<IPostingRuleRepository, EfPostingRuleRepository>();
        services.AddScoped<ILedgerUnitOfWork, EfLedgerUnitOfWork>();

        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IFiscalPeriodService, FiscalPeriodService>();
        services.AddScoped<IPostingRuleService, PostingRuleService>();
        services.AddScoped<JournalService>();
        services.AddScoped<IJournalService>(sp => sp.GetRequiredService<JournalService>());
        services.AddScoped<IPostingService>(sp => sp.GetRequiredService<JournalService>());

        services.AddValidatorsFromAssemblyContaining<LedgerModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/ledger/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(LedgerModule).Assembly, LedgerDbContext.SchemaName, cancellationToken);
}
