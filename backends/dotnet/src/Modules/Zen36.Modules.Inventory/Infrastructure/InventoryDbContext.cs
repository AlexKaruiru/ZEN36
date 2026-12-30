using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Inventory.Domain;

namespace Zen36.Modules.Inventory.Infrastructure;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "inv";

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<Item> Items => Set<Item>();

    public DbSet<ItemGroup> ItemGroups => Set<ItemGroup>();

    public DbSet<Offer> Offers => Set<Offer>();

    public DbSet<StockDocument> Documents => Set<StockDocument>();

    public DbSet<StockBalance> Balances => Set<StockBalance>();

    public DbSet<StockMove> Moves => Set<StockMove>();

    public DbSet<StockBatch> Batches => Set<StockBatch>();

    public DbSet<BatchBalance> BatchBalances => Set<BatchBalance>();

    public DbSet<BatchMove> BatchMoves => Set<BatchMove>();

    internal DbSet<InvDocumentCounter> DocumentCounters => Set<InvDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (SR, SI, ST, SC). Used only through raw SQL.</summary>
internal sealed class InvDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
