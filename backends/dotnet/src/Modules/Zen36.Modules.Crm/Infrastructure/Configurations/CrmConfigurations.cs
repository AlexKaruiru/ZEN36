using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Crm.Domain;

namespace Zen36.Modules.Crm.Infrastructure.Configurations;

// No-delete and freeze rules are hand-written SQL (db/postgres/migrations/crm/002_crm_guards.sql).
internal sealed class CrmAccountConfiguration : IEntityTypeConfiguration<CrmAccount>
{
    public void Configure(EntityTypeBuilder<CrmAccount> b)
    {
        b.ToTable("accounts");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Industry).HasMaxLength(50);
        b.Property(x => x.Email).HasMaxLength(254);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.Website).HasMaxLength(200);
        b.Property(x => x.Owner).HasMaxLength(100);
        b.Property(x => x.CustomerCode).HasMaxLength(50);
        b.HasIndex(x => x.Name).IsUnique();
        b.HasIndex(x => x.CustomerCode);
    }
}

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> b)
    {
        b.ToTable("contacts");
        b.HasKey(x => x.Id);
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.JobTitle).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(254);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.HasOne<CrmAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Email);
    }
}

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> b)
    {
        b.ToTable("leads", t =>
        {
            t.HasCheckConstraint("ck_leads_value", "estimated_value IS NULL OR estimated_value >= 0");
            t.HasCheckConstraint("ck_leads_converted", "(status = 'Converted') = (account_id IS NOT NULL AND contact_id IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Company).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(254);
        b.Property(x => x.Phone).HasMaxLength(30);
        b.Property(x => x.Source).HasMaxLength(50);
        b.Property(x => x.Owner).HasMaxLength(100);
        b.Property(x => x.EstimatedValue).HasPrecision(19, 4);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DisqualifyReason).HasMaxLength(500);
        b.Ignore(x => x.IsClosed);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.Status);
        b.HasOne<CrmAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contact>().WithMany().HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> b)
    {
        b.ToTable("opportunities", t =>
        {
            t.HasCheckConstraint("ck_opportunities_amount", "amount >= 0 AND probability BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_opportunities_closed", "(stage IN ('Won', 'Lost')) = (closed_on IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        b.Property(x => x.Stage).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Owner).HasMaxLength(100);
        b.Property(x => x.LostReason).HasMaxLength(500);
        b.Ignore(x => x.IsClosed);
        b.Ignore(x => x.WeightedAmount);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.AccountId, x.Stage });
        b.HasOne<CrmAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.History).WithOne().HasForeignKey(h => h.OpportunityId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OpportunityStageChangeConfiguration : IEntityTypeConfiguration<OpportunityStageChange>
{
    public void Configure(EntityTypeBuilder<OpportunityStageChange> b)
    {
        b.ToTable("opportunity_stage_changes");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.FromStage).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ToStage).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(500);
    }
}

internal sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> b)
    {
        b.ToTable("activities", t => t.HasCheckConstraint(
            "ck_activities_one_target", "num_nonnulls(lead_id, account_id, opportunity_id) = 1"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.AssignedTo).HasMaxLength(100);
        b.Property(x => x.Outcome).HasMaxLength(1000);
        b.HasIndex(x => x.LeadId);
        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => x.OpportunityId);
        b.HasIndex(x => new { x.AssignedTo, x.DoneOn });
        b.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CrmAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> b)
    {
        b.ToTable("tickets", t => t.HasCheckConstraint(
            "ck_tickets_resolved", "(status IN ('Resolved', 'Closed')) = (resolved_at IS NOT NULL AND resolution IS NOT NULL)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Subject).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Category).HasMaxLength(50);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.AssignedTo).HasMaxLength(100);
        b.Property(x => x.Resolution).HasMaxLength(1000);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.Status, x.DueAt });
        b.HasIndex(x => x.AccountId);
        b.HasOne<CrmAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Contact>().WithMany().HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Comments).WithOne().HasForeignKey(c => c.TicketId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Comments).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> b)
    {
        b.ToTable("ticket_comments");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
    }
}

internal sealed class CrmDocumentCounterConfiguration : IEntityTypeConfiguration<CrmDocumentCounter>
{
    public void Configure(EntityTypeBuilder<CrmDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
