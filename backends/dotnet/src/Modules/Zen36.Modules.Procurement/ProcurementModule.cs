using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Application.Services;
using Zen36.Modules.Procurement.Domain;
using Zen36.Modules.Procurement.Infrastructure.Repositories.Ef;
using Zen36.Modules.Procurement.Infrastructure;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Procurement;

/// <summary>Registers Procurement (licence code "proc"). Needs the Ledger ("fin") and Inventory ("inv") for stock lines.</summary>
public sealed class ProcurementModule : IModule
{
    public string Code => "proc";

    public string Name => "Procurement";

    /// <summary>Same as modules/proc.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "proc.orders.view", "proc.orders.edit", "proc.orders.approve", "proc.receipts.edit",
        "proc.receipts.approve", "proc.invoices.match",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(PurchaseOrder.RecordType), Setting.Approval(GoodsReceipt.RecordType), Setting.Approval(PurchaseReturn.RecordType),
        Setting.Approval(LandedCost.RecordType),
        Setting.Account("Procurement:GoodsReceivedNotInvoicedAccountCode", "Liability"),
        Setting.Account("Procurement:LandedCostAccountCode", "Liability"), Setting.Account("Procurement:SoldGoodsCostAccountCode", "Expense"),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<PurchaseOrder>("proc.orders.approve", "/proc/purchase-orders/:id", PurchaseOrder.RecordType, r => r.Number, about: r => r.SupplierName, amount: r => (r.NetTotal, r.CurrencyCode)),
        ApprovalNotice.For<GoodsReceipt>("proc.receipts.approve", "/proc/goods-receipts/:id", GoodsReceipt.RecordType, r => r.Number, about: r => r.OrderNumber),
        ApprovalNotice.For<PurchaseReturn>("proc.receipts.approve", "/proc/returns/:id", PurchaseReturn.RecordType, r => r.Number, about: r => r.SupplierCode, party: PartyKinds.Supplier),
        ApprovalNotice.For<LandedCost>("proc.receipts.approve", "/proc/landed-costs/:id", LandedCost.RecordType, r => r.Number, about: r => r.Reference ?? r.WarehouseCode),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ProcurementDbContext>(configuration);
        services.Configure<ProcurementOptions>(configuration.GetSection(ProcurementOptions.SectionName));

        services.AddScoped<IProcRepository, EfProcRepository>();
        services.AddScoped<IProcUnitOfWork, EfProcUnitOfWork>();
        services.AddScoped<IPurchasingService, PurchasingService>();
        services.AddScoped<IPurchaseReturnRepository, EfPurchaseReturnRepository>();
        services.AddScoped<IPurchaseReturnService, PurchaseReturnService>();
        services.AddScoped<ILandedCostRepository, EfLandedCostRepository>();
        services.AddScoped<ILandedCostService, LandedCostService>();
        services.AddScoped<IShipmentRepository, EfShipmentRepository>();
        services.AddScoped<IShipmentService, ShipmentService>();
        services.AddScoped<IReminderSource, ShipmentReminders>();
        services.AddScoped<PurchaseChoicesService>();

        services.AddValidatorsFromAssemblyContaining<ProcurementModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/proc/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(ProcurementModule).Assembly, ProcurementDbContext.SchemaName, cancellationToken);
}
