using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Legal.Domain;

namespace Zen36.Modules.Legal.Infrastructure.Configurations;

// No-delete and freeze triggers are hand-written SQL (db/postgres/migrations/legal/002_legal_guards.sql).
internal sealed class LegalContractConfiguration : IEntityTypeConfiguration<LegalContract>
{
    public void Configure(EntityTypeBuilder<LegalContract> b)
    {
        b.ToTable("contracts", t =>
        {
            t.HasCheckConstraint("ck_contracts_dates", "end_date IS NULL OR end_date >= start_date");
            t.HasCheckConstraint("ck_contracts_terms", "notice_days BETWEEN 0 AND 3650 AND (value IS NULL OR value >= 0) AND (NOT auto_renew OR (end_date IS NOT NULL AND renewal_term_months BETWEEN 1 AND 120))");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Counterparty).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContractType).HasMaxLength(50);
        b.Property(x => x.Owner).HasMaxLength(100);
        b.Property(x => x.Value).HasPrecision(19, 4);
        b.Property(x => x.CurrencyCode).HasMaxLength(3);
        b.Property(x => x.TerminationReason).HasMaxLength(1000);
        b.Ignore(x => x.NoticeDate);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.EndDate);
        b.HasMany(x => x.Renewals).WithOne().HasForeignKey(r => r.ContractId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Renewals).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ContractRenewalConfiguration : IEntityTypeConfiguration<ContractRenewal>
{
    public void Configure(EntityTypeBuilder<ContractRenewal> b)
    {
        b.ToTable("contract_renewals", t => t.HasCheckConstraint("ck_contract_renewals_dates", "new_end_date > previous_end_date"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(1000);
    }
}

internal sealed class LegalCaseConfiguration : IEntityTypeConfiguration<LegalCase>
{
    public void Configure(EntityTypeBuilder<LegalCase> b)
    {
        b.ToTable("cases", t => t.HasCheckConstraint("ck_cases_dates", "closed_on IS NULL OR closed_on >= opened_on"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.CaseType).HasMaxLength(50);
        b.Property(x => x.Forum).HasMaxLength(200);
        b.Property(x => x.CourtReference).HasMaxLength(100);
        b.Property(x => x.OpposingParty).HasMaxLength(200);
        b.Property(x => x.OurRole).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Counsel).HasMaxLength(200);
        b.Property(x => x.Exposure).HasPrecision(19, 4);
        b.Property(x => x.Outcome).HasMaxLength(1000);
        b.Ignore(x => x.IsOpen);
        b.Ignore(x => x.NextAction);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasMany(x => x.Events).WithOne().HasForeignKey(e => e.CaseId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CaseEventConfiguration : IEntityTypeConfiguration<CaseEvent>
{
    public void Configure(EntityTypeBuilder<CaseEvent> b)
    {
        b.ToTable("case_events");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        b.Property(x => x.NextAction).HasMaxLength(500);
        b.HasIndex(x => x.NextActionOn);
    }
}

internal sealed class ObligationConfiguration : IEntityTypeConfiguration<Obligation>
{
    public void Configure(EntityTypeBuilder<Obligation> b)
    {
        b.ToTable("obligations");
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Authority).HasMaxLength(200);
        b.Property(x => x.Owner).HasMaxLength(100);
        b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.NextDueDate);
        b.HasMany(x => x.Completions).WithOne().HasForeignKey(c => c.ObligationId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Completions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ObligationCompletionConfiguration : IEntityTypeConfiguration<ObligationCompletion>
{
    public void Configure(EntityTypeBuilder<ObligationCompletion> b)
    {
        b.ToTable("obligation_completions");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.EvidenceReference).HasMaxLength(100);
        b.Ignore(x => x.Late);
        b.HasIndex(x => new { x.ObligationId, x.DueDate }).IsUnique();
    }
}

internal sealed class LegalFeeConfiguration : IEntityTypeConfiguration<LegalFee>
{
    public void Configure(EntityTypeBuilder<LegalFee> b)
    {
        b.ToTable("legal_fees", t =>
        {
            t.HasCheckConstraint("ck_legal_fees_target", "(case_id IS NULL) <> (contract_id IS NULL)");
            t.HasCheckConstraint("ck_legal_fees_amount", "amount > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.SupplierInvoiceNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.Description).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.ExpenseAccountCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.TaxCode).HasMaxLength(20);
        b.Property(x => x.BillNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.GrossTotal).HasPrecision(19, 4);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.SupplierCode, x.SupplierInvoiceNumber }).IsUnique();
        b.HasIndex(x => x.BillId).IsUnique();
        b.HasIndex(x => x.CaseId);
        b.HasIndex(x => x.ContractId);
        b.HasOne<LegalCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LegalContract>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LegalDocumentCounterConfiguration : IEntityTypeConfiguration<LegalDocumentCounter>
{
    public void Configure(EntityTypeBuilder<LegalDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
