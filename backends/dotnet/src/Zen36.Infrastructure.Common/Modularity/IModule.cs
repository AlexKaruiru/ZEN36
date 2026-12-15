using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Zen36.Infrastructure.Common.Modularity;

/// <summary>
/// One ERP module (Ledger, Hr, Procurement…). The Host registers it only if the licence enables
/// <see cref="Code"/>; a module that is not licensed has no services and no routes.
/// </summary>
public interface IModule
{
    /// <summary>Licence code from plan.md §6, e.g. "fin".</summary>
    string Code { get; }

    string Name { get; }

    void Register(IServiceCollection services, IConfiguration configuration);

    /// <summary>Apply this module's SQL migrations (db/postgres/migrations/&lt;schema&gt;, own schema only).</summary>
    Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
