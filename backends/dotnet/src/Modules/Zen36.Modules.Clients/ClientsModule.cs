using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Clients.Application;
using Zen36.Modules.Clients.Infrastructure;

namespace Zen36.Modules.Clients;

/// <summary>Licence code "clients": switched on at our own office only, never at a client.</summary>
public sealed class ClientsModule : IModule
{
    public string Code => "clients";

    public string Name => "Our clients";

    /// <summary>Same as modules/clients.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions => [ClientService.View, ClientService.Manage];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ClientsDbContext>(configuration);
        services.AddScoped<IClientStore, EfClientStore>();
        services.AddScoped<ClientService>();
    }

    /// <summary>Runs db/postgres/migrations/clients/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(ClientsModule).Assembly, ClientsDbContext.SchemaName, cancellationToken);
}
