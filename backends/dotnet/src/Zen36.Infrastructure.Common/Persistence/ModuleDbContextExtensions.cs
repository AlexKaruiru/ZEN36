using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Auditing;

namespace Zen36.Infrastructure.Common.Persistence;

public static class ModuleDbContextExtensions
{
    public const string ConnectionStringName = "Zen36";

    /// <summary>
    /// Registers a module's DbContext on PostgreSQL with snake_case names and the audit interceptor.
    /// EF Core is used for data access only: the schema comes from db/postgres/migrations (plain SQL).
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, IConfiguration configuration)
        where TContext : ModuleDbContext
    {
        var connectionString = GetConnectionString(configuration);

        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddDbContext<TContext>((sp, options) =>
            Configure(options, connectionString).AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));
        return services;
    }

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();

    /// <summary>Runs a module's embedded SQL migrations (call from <see cref="Modularity.IModule.MigrateAsync"/>).</summary>
    public static Task RunSqlMigrationsAsync(this IServiceProvider services, Assembly moduleAssembly, string schema, CancellationToken cancellationToken) =>
        services.GetRequiredService<SqlMigrator>().MigrateAsync(
            GetConnectionString(services.GetRequiredService<IConfiguration>()),
            schema,
            SqlMigrationSource.FromAssembly(moduleAssembly, schema),
            cancellationToken);

    private static string GetConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName)
        ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");
}
