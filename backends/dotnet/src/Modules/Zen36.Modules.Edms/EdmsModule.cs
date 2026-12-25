using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Application.Services;
using Zen36.Modules.Edms.Contracts;
using Zen36.Modules.Edms.Infrastructure;
using Zen36.Modules.Edms.Infrastructure.Repositories.Ef;
using Zen36.Modules.Edms.Infrastructure.Storage;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Edms;

/// <summary>Registers document management (licence code "edms"). Other modules attach documents through <see cref="IDocumentAttachments"/>.</summary>
public sealed class EdmsModule : IModule
{
    public string Code => "edms";

    public string Name => "Document management";

    /// <summary>Same as modules/edms.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "edms.documents.view", "edms.documents.upload", "edms.documents.manage", "edms.legal_hold",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Number("Edms:MaxFileMegabytes", new EdmsOptions().MaxFileMegabytes, 1, 100),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<EdmsDbContext>(configuration);
        services.Configure<EdmsOptions>(configuration.GetSection(EdmsOptions.SectionName));
        // A relative path is under the application's folder, wherever it was started from.
        services.AddOptions<EdmsOptions>().PostConfigure<IHostEnvironment>((o, host) =>
            o.StoragePath = string.IsNullOrWhiteSpace(o.StoragePath) ? string.Empty : Path.GetFullPath(o.StoragePath, host.ContentRootPath));

        services.AddScoped<IEdmsRepository, EfEdmsRepository>();
        services.AddScoped<IEdmsUnitOfWork, EfEdmsUnitOfWork>();
        services.AddSingleton<IContentStore, FileSystemContentStore>();
        services.AddScoped<EdmsService>();
        services.AddScoped<IEdmsService>(sp => sp.GetRequiredService<EdmsService>());
        services.AddScoped<IDocumentAttachments>(sp => sp.GetRequiredService<EdmsService>());
    }

    /// <summary>Runs db/postgres/migrations/edms/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(EdmsModule).Assembly, EdmsDbContext.SchemaName, cancellationToken);
}
