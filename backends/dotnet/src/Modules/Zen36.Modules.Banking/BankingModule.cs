using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Banking.Application;
using Zen36.Modules.Banking.Infrastructure;

namespace Zen36.Modules.Banking;

/// <summary>Registers the banking pack (licence code "bnk"): the link to an independent core banking system. Needs fin, hr and core.</summary>
public sealed class BankingModule : IModule
{
    public string Code => "bnk";

    public string Name => "Banking (core banking link)";

    /// <summary>Same as modules/bnk.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
        ["bnk.setup.manage", "bnk.access.view", "bnk.access.request", "bnk.access.approve", "bnk.gl.import", "bnk.gl.post", "bnk.reports.view"];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<BankingDbContext>(configuration);
        services.Configure<BankingOptions>(configuration.GetSection(BankingOptions.SectionName));
        services.AddScoped<IBankingRepository, EfBankingRepository>();
        services.AddScoped<IBankingUnitOfWork, EfBankingUnitOfWork>();
        services.AddScoped<ICoreBankingGateway, ConfiguredCoreBankingGateway>();
        services.AddScoped<BankingSetupService>();
        services.AddScoped<AccessService>();
        services.AddScoped<CoreGlService>();
        services.AddScoped<BankingChoicesService>();
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, BankingReportSource>();
    }

    /// <summary>Runs db/postgres/migrations/bnk/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(BankingModule).Assembly, BankingDbContext.SchemaName, cancellationToken);
}
