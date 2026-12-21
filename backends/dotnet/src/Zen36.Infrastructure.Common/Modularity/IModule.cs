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

    /// <summary>Always registered, whatever the licence says (the core platform: users, roles, permissions).</summary>
    bool AlwaysOn => false;

    /// <summary>Permissions this module checks. Same list as modules/&lt;code&gt;.json (a unit test keeps them equal).
    /// Roles can only grant permissions of switched-on modules, and tokens only carry those.</summary>
    IReadOnlyList<string> Permissions => [];

    void Register(IServiceCollection services, IConfiguration configuration);

    /// <summary>Apply this module's SQL migrations (db/postgres/migrations/&lt;schema&gt;, own schema only).</summary>
    Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
