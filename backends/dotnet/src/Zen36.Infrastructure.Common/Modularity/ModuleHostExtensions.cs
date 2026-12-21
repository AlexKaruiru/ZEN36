using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Zen36.Infrastructure.Common.Modularity;

public static class ModuleHostExtensions
{
    /// <summary>
    /// Registers the licensed modules and MVC. Controllers of modules that are not licensed are removed
    /// from MVC, so their routes return 404: the backend is the real lock, not the frontend menu.
    /// </summary>
    public static IMvcBuilder AddZen36Modules(this WebApplicationBuilder builder, params IModule[] allModules)
    {
        var licensing = builder.Configuration.GetSection(LicensingOptions.SectionName).Get<LicensingOptions>() ?? new();
        var enabled = allModules
            .Where(m => m.AlwaysOn || licensing.EnabledModules.Contains(m.Code, StringComparer.OrdinalIgnoreCase))
            .ToList();

        foreach (var module in enabled)
        {
            module.Register(builder.Services, builder.Configuration);
        }

        builder.Services.AddSingleton(new ModuleRegistry(enabled));
        builder.Services.AddSingleton<Persistence.SqlMigrator>();
        builder.Services.Configure<Auditing.ApprovalOptions>(builder.Configuration.GetSection(Auditing.ApprovalOptions.SectionName));
        builder.Services.AddSingleton<SharedKernel.Auditing.IApprovalPolicy, Auditing.ConfigApprovalPolicy>();

        var enabledAssemblies = enabled.Select(m => m.GetType().Assembly).ToHashSet();
        var disabledAssemblies = allModules.Select(m => m.GetType().Assembly).Where(a => !enabledAssemblies.Contains(a)).ToHashSet();

        return builder.Services
            .AddControllers(o => o.Conventions.Add(new ApiPrefixConvention(ApiRoutes.Prefix)))
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApplicationPartManager(apm =>
            {
                foreach (var part in apm.ApplicationParts.OfType<AssemblyPart>().Where(p => disabledAssemblies.Contains(p.Assembly)).ToList())
                {
                    apm.ApplicationParts.Remove(part);
                }

                foreach (var assembly in enabledAssemblies.Where(a => !apm.ApplicationParts.OfType<AssemblyPart>().Any(p => p.Assembly == a)))
                {
                    apm.ApplicationParts.Add(new AssemblyPart(assembly));
                }
            });
    }

    /// <summary>Runs each licensed module's migrations. Used in development and tests (Database:MigrateOnStartup).</summary>
    public static async Task MigrateModulesAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        var registry = app.Services.GetRequiredService<ModuleRegistry>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuleHostExtensions));
        await using var scope = app.Services.CreateAsyncScope();
        foreach (var module in registry.Enabled)
        {
            logger.LogInformation("Migrating module {Module}", module.Code);
            await module.MigrateAsync(scope.ServiceProvider, cancellationToken);
        }
    }
}
