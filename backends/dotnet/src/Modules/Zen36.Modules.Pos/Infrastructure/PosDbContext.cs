using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Pos.Domain;

namespace Zen36.Modules.Pos.Infrastructure;

public sealed class PosDbContext(DbContextOptions<PosDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "pos";

    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();

    public DbSet<Till> Tills => Set<Till>();

    public DbSet<Shift> Shifts => Set<Shift>();

    public DbSet<PosSale> Sales => Set<PosSale>();

    public DbSet<HeldSale> HeldSales => Set<HeldSale>();

    public DbSet<CashReason> CashReasons => Set<CashReason>();

    public DbSet<CashMovement> CashMovements => Set<CashMovement>();

    internal DbSet<PosDocumentCounter> DocumentCounters => Set<PosDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PosDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (SHIFT, RCPT). Used only through raw SQL.</summary>
internal sealed class PosDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
