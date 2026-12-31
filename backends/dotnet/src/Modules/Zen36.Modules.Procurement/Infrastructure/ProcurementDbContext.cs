using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Procurement.Domain;

namespace Zen36.Modules.Procurement.Infrastructure;

public sealed class ProcurementDbContext(DbContextOptions<ProcurementDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "proc";

    public DbSet<PurchaseOrder> Orders => Set<PurchaseOrder>();

    public DbSet<GoodsReceipt> Receipts => Set<GoodsReceipt>();

    public DbSet<SupplierInvoice> Invoices => Set<SupplierInvoice>();

    public DbSet<PurchaseReturn> Returns => Set<PurchaseReturn>();

    public DbSet<LandedCost> LandedCosts => Set<LandedCost>();

    public DbSet<Shipment> Shipments => Set<Shipment>();

    internal DbSet<ProcDocumentCounter> DocumentCounters => Set<ProcDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProcurementDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (PO, GRN, PI, PRT, LC, SHP). Used only through raw SQL.</summary>
internal sealed class ProcDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
