using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Sales.Domain;

namespace Zen36.Modules.Sales.Infrastructure;

public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "sales";

    public DbSet<SalesOrder> Orders => Set<SalesOrder>();

    public DbSet<Delivery> Deliveries => Set<Delivery>();

    public DbSet<SalesInvoice> Invoices => Set<SalesInvoice>();

    public DbSet<SalesReturn> Returns => Set<SalesReturn>();

    public DbSet<SalesQuote> Quotes => Set<SalesQuote>();

    public DbSet<PriceList> PriceLists => Set<PriceList>();

    public DbSet<CustomerTerms> CustomerTerms => Set<CustomerTerms>();

    internal DbSet<SalesDocumentCounter> DocumentCounters => Set<SalesDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (QUO, SO, DN, SIV, SRT). Used only through raw SQL.</summary>
internal sealed class SalesDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
