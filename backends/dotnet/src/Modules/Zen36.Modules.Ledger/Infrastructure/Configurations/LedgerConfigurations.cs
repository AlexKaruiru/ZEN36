using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Infrastructure.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("accounts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class PostingRuleConfiguration : IEntityTypeConfiguration<PostingRule>
{
    public void Configure(EntityTypeBuilder<PostingRule> b)
    {
        b.ToTable("posting_rules");
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(PostingRule.CodeMaxLength).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.Code).IsUnique(); // includes soft-deleted rules: a code is never reused

        b.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.PostingRuleId)
            .OnDelete(DeleteBehavior.Cascade); // lines live and die with their rule (replaced on update)
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class PostingRuleLineConfiguration : IEntityTypeConfiguration<PostingRuleLine>
{
    public void Configure(EntityTypeBuilder<PostingRuleLine> b)
    {
        b.ToTable("posting_rule_lines");
        b.HasKey(x => x.Id);
        b.Property(x => x.Side).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.AmountKey).HasMaxLength(30).IsRequired();
        b.Property(x => x.Memo).HasMaxLength(200);
        b.HasIndex(x => new { x.PostingRuleId, x.LineNo }).IsUnique();
    }
}

internal sealed class FiscalPeriodConfiguration : IEntityTypeConfiguration<FiscalPeriod>
{
    public void Configure(EntityTypeBuilder<FiscalPeriod> b)
    {
        // No-overlap exclusion constraint and the closed-period trigger are hand-written SQL
        // (db/postgres/migrations/ledger/004_fiscal_period_guards.sql).
        b.ToTable("fiscal_periods", t => t.HasCheckConstraint("ck_fiscal_periods_dates", "end_date >= start_date"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.StartDate);
    }
}

internal sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> b)
    {
        b.ToTable("journal_entries");
        b.HasKey(x => x.Id);
        b.Property(x => x.Reference).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SourceModule).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.EntryDate);
        b.Ignore(x => x.TotalDebit);
        b.Ignore(x => x.TotalCredit);

        b.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class JournalLineConfiguration : IEntityTypeConfiguration<JournalLine>
{
    public void Configure(EntityTypeBuilder<JournalLine> b)
    {
        b.ToTable("journal_lines", t =>
        {
            t.HasCheckConstraint("ck_journal_lines_one_side", "(debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.AccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Debit).HasPrecision(19, 4);
        b.Property(x => x.Credit).HasPrecision(19, 4);
        b.Property(x => x.Memo).HasMaxLength(500);
        b.HasIndex(x => new { x.JournalEntryId, x.LineNo }).IsUnique();
        b.HasIndex(x => x.AccountId);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class JournalCounterConfiguration : IEntityTypeConfiguration<JournalCounter>
{
    public void Configure(EntityTypeBuilder<JournalCounter> b)
    {
        b.ToTable("journal_counters");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasData(new JournalCounter { Id = 1, LastNumber = 0 });
    }
}
