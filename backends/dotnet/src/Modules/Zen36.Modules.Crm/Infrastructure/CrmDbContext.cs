using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Crm.Domain;

namespace Zen36.Modules.Crm.Infrastructure;

public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "crm";

    public DbSet<CrmAccount> Accounts => Set<CrmAccount>();

    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<Lead> Leads => Set<Lead>();

    public DbSet<Opportunity> Opportunities => Set<Opportunity>();

    public DbSet<Activity> Activities => Set<Activity>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    internal DbSet<CrmDocumentCounter> DocumentCounters => Set<CrmDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrmDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (LEAD, OPP, TKT). Used only through raw SQL.</summary>
internal sealed class CrmDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
