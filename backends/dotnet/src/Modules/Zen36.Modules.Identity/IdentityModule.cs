using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Infrastructure;
using Zen36.Modules.Identity.Infrastructure.Repositories.Ef;
using Zen36.Modules.Identity.Infrastructure.Security;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity;

/// <summary>
/// Core platform (licence code "core", always on): users, roles, permissions, sign-in and security events. Every other
/// module only sees the signed-in user through ICurrentUser and the permission claims in the token.
/// </summary>
public sealed class IdentityModule : IModule
{
    public string Code => "core";

    public string Name => "Core";

    public bool AlwaysOn => true;

    /// <summary>Same as modules/core.json.</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "core.settings.view", "core.settings.edit", "core.users.view", "core.users.manage", "core.users.approve", "core.roles.view", "core.roles.manage",
        "core.roles.approve", "core.security.view", AuditPermissions.BypassOwnerDelete, "core.org.view", "core.org.manage",
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<IdentityDbContext>(configuration);
        services.Configure<IamOptions>(configuration.GetSection(IamOptions.SectionName));

        services.AddScoped<IIdentityRepository, EfIdentityRepository>();
        services.AddScoped<IIdentityUnitOfWork, EfIdentityUnitOfWork>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddScoped<PermissionResolver>();
        services.AddScoped<IUserPermissionSource>(sp => sp.GetRequiredService<PermissionResolver>());
        services.AddScoped<AuthService>();
        services.AddScoped<DemoUserSeeder>();
        services.AddScoped<IAuthService>(sp => sp.GetRequiredService<AuthService>());
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<Contracts.IUserDirectory, UserDirectory>();
        services.AddScoped<OrganisationService>();
        services.AddScoped<Contracts.IOrganisation>(sp => sp.GetRequiredService<OrganisationService>());

        services.AddValidatorsFromAssemblyContaining<IdentityModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/iam/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(IdentityModule).Assembly, IdentityDbContext.SchemaName, cancellationToken);
}
