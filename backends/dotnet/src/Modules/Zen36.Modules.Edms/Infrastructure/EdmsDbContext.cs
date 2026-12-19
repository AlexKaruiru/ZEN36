using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Edms.Domain;

namespace Zen36.Modules.Edms.Infrastructure;

public sealed class EdmsDbContext(DbContextOptions<EdmsDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "edms";

    public DbSet<Folder> Folders => Set<Folder>();

    public DbSet<Document> Documents => Set<Document>();

    internal DbSet<EdmsDocumentCounter> DocumentCounters => Set<EdmsDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EdmsDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (DOC). Used only through raw SQL.</summary>
internal sealed class EdmsDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
