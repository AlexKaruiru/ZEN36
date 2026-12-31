using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Services;
using Zen36.Modules.Sales.Domain;
using Zen36.Modules.Sales.Infrastructure.Repositories.Ef;
using Zen36.Modules.Sales.Infrastructure;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Sales;

/// <summary>Registers Sales (licence code "sales"). Needs the Ledger ("fin") and Inventory ("inv") for stock lines.</summary>
public sealed class SalesModule : IModule
{
    public string Code => "sales";

    public string Name => "Sales";

    /// <summary>Same as modules/sales.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "sales.orders.view", "sales.orders.edit", "sales.orders.approve", "sales.deliveries.edit",
        "sales.deliveries.approve", "sales.invoices.create", "sales.prices.edit", "sales.credit.override",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(SalesQuote.RecordType), Setting.Approval(SalesOrder.RecordType), Setting.Approval(Delivery.RecordType), Setting.Approval(SalesReturn.RecordType),
        Setting.Account("Sales:CostOfSalesAccountCode", "Expense"),
        Setting.Flag("Sales:CheckCredit", true), Setting.Number("Sales:OverdueDaysAllowed", 30, 0, 3650), Setting.Flag("Sales:ReserveStock", true),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<SalesQuote>("sales.orders.approve", "/sales/quotes/:id", SalesQuote.RecordType, r => r.Number, about: r => r.CustomerName, amount: r => (r.NetTotal, r.CurrencyCode)),
        ApprovalNotice.For<SalesOrder>("sales.orders.approve", "/sales/sales-orders/:id", SalesOrder.RecordType, r => r.Number, about: r => r.CustomerName, amount: r => (r.NetTotal, r.CurrencyCode)),
        ApprovalNotice.For<Delivery>("sales.deliveries.approve", "/sales/deliveries/:id", Delivery.RecordType, r => r.Number, about: r => r.OrderNumber),
        ApprovalNotice.For<SalesReturn>("sales.deliveries.approve", "/sales/returns/:id", SalesReturn.RecordType, r => r.Number, about: r => r.CustomerCode, party: PartyKinds.Customer),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<SalesDbContext>(configuration);
        services.Configure<SalesOptions>(configuration.GetSection(SalesOptions.SectionName));

        services.AddScoped<ISalesRepository, EfSalesRepository>();
        services.AddScoped<ISalesUnitOfWork, EfSalesUnitOfWork>();
        services.AddScoped<IQuoteRepository, EfQuoteRepository>();
        services.AddScoped<IPriceRepository, EfPriceRepository>();
        services.AddScoped<SaleLineChecks>();
        services.AddScoped<SaleOffers>();
        services.AddScoped<OrderChecks>();
        services.AddScoped<IStockReservations, OrderReservations>();
        services.AddScoped<SalesChoicesService>();
        services.AddScoped<IPriceService, PriceService>();
        services.AddScoped<IQuoteService, QuoteService>();
        services.AddScoped<IReminderSource, QuoteReminders>();
        services.AddScoped<ISellingService, SellingService>();
        services.AddScoped<ISalesReturnRepository, EfSalesReturnRepository>();
        services.AddScoped<ISalesReturnService, SalesReturnService>();

        services.AddValidatorsFromAssemblyContaining<SalesModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/sales/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(SalesModule).Assembly, SalesDbContext.SchemaName, cancellationToken);
}
