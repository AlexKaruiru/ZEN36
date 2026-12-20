using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Legal.Domain;

namespace Zen36.Modules.Legal.Infrastructure;

public sealed class LegalDbContext(DbContextOptions<LegalDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "legal";

    public DbSet<LegalContract> Contracts => Set<LegalContract>();

    public DbSet<LegalCase> Cases => Set<LegalCase>();

    public DbSet<Obligation> Obligations => Set<Obligation>();

    public DbSet<LegalFee> Fees => Set<LegalFee>();

    internal DbSet<LegalDocumentCounter> DocumentCounters => Set<LegalDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LegalDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (LC, CASE, OBL, FEE). Used only through raw SQL.</summary>
internal sealed class LegalDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
