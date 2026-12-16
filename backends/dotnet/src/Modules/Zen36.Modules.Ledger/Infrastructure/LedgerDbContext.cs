using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Infrastructure;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "ledger";

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();

    public DbSet<PostingRule> PostingRules => Set<PostingRule>();

    internal DbSet<JournalCounter> JournalCounters => Set<JournalCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LedgerDbContext).Assembly);
}

/// <summary>Single-row counter for gap-free journal numbers (row-locked by UPDATE … RETURNING).</summary>
internal sealed class JournalCounter
{
    public int Id { get; set; }

    public long LastNumber { get; set; }
}
