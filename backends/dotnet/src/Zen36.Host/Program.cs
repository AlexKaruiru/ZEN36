using Scalar.AspNetCore;
using Serilog;
using Zen36.Infrastructure.Common;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Crm;
using Zen36.Modules.Edms;
using Zen36.Modules.FixedAssets;
using Zen36.Modules.Hr;
using Zen36.Modules.Inventory;
using Zen36.Modules.Ledger;
using Zen36.Modules.Legal;
using Zen36.Modules.Pos;
using Zen36.Modules.Procurement;
using Zen36.Modules.Sales;
using Zen36.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration).WriteTo.Console());

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
    c.ProblemDetails.Extensions.TryAdd("traceId", c.HttpContext.TraceIdentifier));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Every module the product has. The licence (Licensing:EnabledModules) decides which are switched on.
builder.AddZen36Modules(
    new LedgerModule(),
    new FixedAssetsModule(),
    new InventoryModule(),
    new ProcurementModule(),
    new SalesModule(),
    new HrModule(),
    new EdmsModule(),
    new LegalModule(),
    new CrmModule(),
    new PosModule());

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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapControllers();
app.MapHealthChecks("/health");

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.MigrateModulesAsync();
}

await app.RunAsync();

/// <summary>Visible to WebApplicationFactory in integration tests.</summary>
public partial class Program;
