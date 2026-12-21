using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.Modules.Crm.Application.Services;
using Zen36.Modules.Crm.Infrastructure;
using Zen36.Modules.Crm.Infrastructure.Repositories.Ef;

namespace Zen36.Modules.Crm;

/// <summary>Registers CRM (licence code "crm").</summary>
public sealed class CrmModule : IModule
{
    public string Code => "crm";

    public string Name => "CRM";

    /// <summary>Same as modules/crm.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "crm.accounts.view", "crm.accounts.manage", "crm.leads.manage", "crm.opportunities.manage",
        "crm.opportunities.view_all", "crm.activities.manage", "crm.tickets.manage",
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<CrmDbContext>(configuration);
        services.Configure<CrmOptions>(configuration.GetSection(CrmOptions.SectionName));

        services.AddScoped<ICrmRepository, EfCrmRepository>();
        services.AddScoped<ICrmUnitOfWork, EfCrmUnitOfWork>();
        services.AddScoped<ICrmService, CrmService>();

        services.AddValidatorsFromAssemblyContaining<CrmModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/crm/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(CrmModule).Assembly, CrmDbContext.SchemaName, cancellationToken);
}
