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
        var enabled = LicensedModules(builder.Configuration, allModules);

        // Last, so that what the client chose on the settings screen wins over the files. Filled at start by SettingsLoader.
        var overrides = new SettingOverrides();
        ((IConfigurationBuilder)builder.Configuration).Add(overrides);
        builder.Services.AddSingleton(overrides);

        foreach (var module in enabled)
        {
            module.Register(builder.Services, builder.Configuration);
        }

        builder.Services.AddSingleton(new ModuleRegistry(enabled));
        builder.Services.AddSingleton(new ModuleCatalog([.. allModules.Select(m => new CatalogModule(m.Code, m.Name, m.AlwaysOn, [.. Needs(m, allModules).Select(n => n.Code)]))]));
        builder.Services.AddSingleton(ClientMenu.Read(builder.Configuration, enabled, allModules.Select(m => m.Code)));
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

    /// <summary>
    /// Licensing:EnabledModules plus the always-on modules, in the product's order (registration and migrations rely on it).
    /// A client's own list replaces the default one completely; an unknown code, or a module without one it needs, stops the
    /// start.
    /// </summary>
    public static IReadOnlyList<IModule> LicensedModules(IConfiguration configuration, IReadOnlyList<IModule> allModules)
    {
        var licensed = (configuration.ReadWholeList(LicensingOptions.EnabledModulesPath) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ModuleCodes.Check(licensed, allModules.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase), LicensingOptions.EnabledModulesPath);
        List<IModule> enabled = [.. allModules.Where(m => m.AlwaysOn || licensed.Contains(m.Code))];
        var missing = enabled
            .Select(m => (m.Code, Needs: Needs(m, allModules).Where(n => !enabled.Contains(n)).Select(n => n.Code).ToList()))
            .Where(x => x.Needs.Count > 0)
            .Select(x => $"{x.Code} needs {string.Join(" and ", x.Needs)}")
            .ToList();
        return missing.Count == 0
            ? enabled
            : throw new InvalidOperationException($"{LicensingOptions.EnabledModulesPath}: {string.Join("; ", missing)}. Add what is missing, or take the module out.");
    }

    /// <summary>The modules whose Contracts this one uses, read from its compiled references so it is always right.</summary>
    public static IReadOnlyList<IModule> Needs(IModule module, IReadOnlyList<IModule> allModules)
    {
        var references = module.GetType().Assembly.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.Ordinal);
        return [.. allModules.Where(m => references.Contains(m.GetType().Assembly.GetName().Name))];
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
