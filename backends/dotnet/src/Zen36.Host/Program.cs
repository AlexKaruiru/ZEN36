using Scalar.AspNetCore;
using Serilog;
using Zen36.Infrastructure.Common;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Crm;
using Zen36.Modules.Edms;
using Zen36.Modules.FixedAssets;
using Zen36.Modules.Hr;
using Zen36.Modules.Identity;
using Zen36.Modules.Inventory;
using Zen36.Modules.Ledger;
using Zen36.Modules.Legal;
using Zen36.Modules.Pos;
using Zen36.Modules.Education;
using Zen36.Modules.Tax;
using Zen36.Modules.Healthcare;
using Zen36.Modules.Projects;
using Zen36.Modules.Banking;
using Zen36.Modules.Reporting;
using Zen36.Modules.Procurement;
using Zen36.Modules.Sales;
using Zen36.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

// Per-PC settings such as the local database password (appsettings.<Environment>.local.json, git-ignored). Placed right
// after appsettings.<Environment>.json so environment variables, the command line and test hosts still override it.
{
    var local = new Microsoft.Extensions.Configuration.Json.JsonConfigurationSource
    {
        Path = $"appsettings.{builder.Environment.EnvironmentName}.local.json",
        Optional = true,
        FileProvider = builder.Environment.ContentRootFileProvider,
    };
    var sources = ((Microsoft.Extensions.Configuration.IConfigurationBuilder)builder.Configuration).Sources;
    var envFile = sources.ToList().FindLastIndex(x => x is Microsoft.Extensions.Configuration.Json.JsonConfigurationSource j
        && string.Equals(j.Path, $"appsettings.{builder.Environment.EnvironmentName}.json", StringComparison.OrdinalIgnoreCase));
    sources.Insert(envFile + 1, local);
}

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration).WriteTo.Console());

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
    c.ProblemDetails.Extensions.TryAdd("traceId", c.HttpContext.TraceIdentifier));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.AddZen36Authentication(); // sign-in for every module: Auth section (Internal JWT or External OIDC)
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Every module the product has. The licence (Licensing:EnabledModules) decides which are switched on; core is always on.
builder.AddZen36Modules(
    new IdentityModule(),
    new LedgerModule(),
    new FixedAssetsModule(),
    new InventoryModule(),
    new ProcurementModule(),
    new SalesModule(),
    new HrModule(),
    new EdmsModule(),
    new LegalModule(),
    new CrmModule(),
    new PosModule(),
    new ReportingModule(),
    new EducationModule(),
    new TaxModule(),
    new HealthcareModule(),
    new ProjectsModule(),
    new BankingModule());

var app = builder.Build();

// `Zen36.Host migrate`: apply pending SQL migrations (db/postgres/migrations) for licensed modules, then exit.
// Deployments run this step before starting the new version.
if (args.Contains("migrate"))
{
    await app.MigrateModulesAsync();
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapZen36Jwks();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.MigrateModulesAsync();
}

await app.RunAsync();

/// <summary>Visible to WebApplicationFactory in integration tests.</summary>
public partial class Program;
