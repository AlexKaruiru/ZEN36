using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Application.Services;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Inventory.Domain;
using Zen36.Modules.Inventory.Infrastructure;
using Zen36.Modules.Inventory.Infrastructure.Repositories.Ef;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Inventory;

/// <summary>Registers Inventory (licence code "inv"). Needs the Ledger ("fin", always on) for posting stock value.</summary>
public sealed class InventoryModule : IModule
{
    public string Code => "inv";

    public string Name => "Inventory";

    /// <summary>Same as modules/inv.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "inv.setup.edit", "inv.stock.view", "inv.receipts.edit", "inv.issues.edit",
        "inv.transfers.edit", "inv.counts.edit", "inv.documents.approve",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        .. Enum.GetValues<StockDocumentKind>().Where(kind => kind != StockDocumentKind.CostChange).Select(kind => Setting.Approval(StockDocument.RecordTypeOf(kind))),
        Setting.Approval(Offer.RecordType),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<StockDocument>("inv.documents.approve", "/inv/stock-documents/:id", d => d.RecordType, d => d.Number, about: d => d.WarehouseCode),
        ApprovalNotice.For<Offer>("inv.documents.approve", "/inv/offers/:id", Offer.RecordType, o => o.Code, about: o => o.Name),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<InventoryDbContext>(configuration);
        services.Configure<InventoryOptions>(configuration.GetSection(InventoryOptions.SectionName));

        services.AddScoped<IWarehouseRepository, EfWarehouseRepository>();
        services.AddScoped<IItemRepository, EfItemRepository>();
        services.AddScoped<IStockRepository, EfStockRepository>();
        services.AddScoped<IOfferRepository, EfOfferRepository>();
        services.AddScoped<IStockQueries, EfStockQueries>();
        services.AddScoped<IInvUnitOfWork, EfInvUnitOfWork>();

        services.AddScoped<IInventorySetupService, InventorySetupService>();
        services.AddScoped<IImportTarget>(sp => new ImportTarget<CreateItemRequest>("items", sp.GetRequiredService<IInventorySetupService>().ImportItemsAsync));
        services.AddScoped<ISettingChoices, WarehouseSettingChoices>();
        services.AddScoped<OfferService>();
        services.AddScoped<IOfferService>(sp => sp.GetRequiredService<OfferService>());
        services.AddScoped<IOffers>(sp => sp.GetRequiredService<OfferService>());
        services.AddScoped<StockService>();
        services.AddScoped<IStockService>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockReceiving>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockIssuing>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockTakeBack>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockSendBack>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockCosting>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IInventoryCatalog>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IInventoryList>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IItemSelling>(sp => sp.GetRequiredService<StockService>());
        services.AddScoped<IStockOnHand>(sp => sp.GetRequiredService<StockService>());

        services.AddValidatorsFromAssemblyContaining<InventoryModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/inv/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(InventoryModule).Assembly, InventoryDbContext.SchemaName, cancellationToken);
}
