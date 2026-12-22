using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;
using Zen36.Modules.Projects.Application;
using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Infrastructure;

internal sealed class EfProjectRepository(ProjectsDbContext db) : IProjectRepository
{
    public async Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity
    {
        IQueryable<T> query = db.Set<T>();
        return await (where is null ? query : query.Where(where)).ToListAsync(cancellationToken);
    }

    public void Add<T>(T entity)
        where T : Entity => db.Set<T>().Add(entity);

    public void Remove<T>(T entity)
        where T : Entity => db.Set<T>().Remove(entity);
}

internal sealed class EfProjectUnitOfWork(ProjectsDbContext db) : IProjectUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> b)
    {
        b.ToTable("projects", t => t.HasCheckConstraint("ck_projects_contract", "contract_value >= 0 AND (end_date IS NULL OR end_date >= start_date)"));
        b.Ignore(x => x.IsActive);
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Manager).HasMaxLength(100);
        b.Property(x => x.CustomerCode).HasMaxLength(30);
        b.Property(x => x.Branch).HasMaxLength(50);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20);
        b.Property(x => x.TaxCode).HasMaxLength(10);
        b.Property(x => x.ContractValue).HasPrecision(19, 2);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.Manager);
        b.HasMany(x => x.Tasks).WithOne().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Members).WithOne().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Milestones).WithOne().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Tasks).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.Navigation(x => x.Members).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.Navigation(x => x.Milestones).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class ProjectTaskConfiguration : IEntityTypeConfiguration<ProjectTask>
{
    public void Configure(EntityTypeBuilder<ProjectTask> b)
    {
        b.ToTable("tasks", t => t.HasCheckConstraint("ck_tasks_budget", "budget_hours >= 0 AND budget_cost >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.BudgetHours).HasPrecision(9, 2);
        b.Property(x => x.BudgetCost).HasPrecision(19, 2);
        b.HasIndex(x => new { x.ProjectId, x.Code }).IsUnique();
    }
}

internal sealed class ProjectMemberConfiguration : IEntityTypeConfiguration<ProjectMember>
{
    public void Configure(EntityTypeBuilder<ProjectMember> b)
    {
        b.ToTable("members", t => t.HasCheckConstraint("ck_members_rates", "cost_rate >= 0 AND bill_rate >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.UserName).HasMaxLength(100);
        b.Property(x => x.Role).HasMaxLength(100);
        b.Property(x => x.CostRate).HasPrecision(19, 2);
        b.Property(x => x.BillRate).HasPrecision(19, 2);
        b.HasIndex(x => new { x.ProjectId, x.UserName }).IsUnique();
    }
}

internal sealed class MilestoneConfiguration : IEntityTypeConfiguration<Milestone>
{
    public void Configure(EntityTypeBuilder<Milestone> b)
    {
        b.ToTable("milestones", t => t.HasCheckConstraint("ck_milestones_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.HasIndex(x => new { x.ProjectId, x.Sequence }).IsUnique();
    }
}

internal sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> b)
    {
        b.ToTable("time_entries", t => t.HasCheckConstraint("ck_time_entries_hours", "hours > 0 AND hours <= 24 AND cost_rate >= 0 AND bill_rate >= 0"));
        b.Ignore(x => x.Cost);
        b.Ignore(x => x.Value);
        b.Ignore(x => x.CanEdit);
        b.Property(x => x.Person).HasMaxLength(100);
        b.Property(x => x.Hours).HasPrecision(5, 2);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.CostRate).HasPrecision(19, 2);
        b.Property(x => x.BillRate).HasPrecision(19, 2);
        b.Property(x => x.ApprovedBy).HasMaxLength(100);
        b.Property(x => x.RejectReason).HasMaxLength(300);
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.HasIndex(x => new { x.ProjectId, x.Status });
        b.HasIndex(x => new { x.Person, x.WorkDate });
        b.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProjectTask>().WithMany().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProjectCostConfiguration : IEntityTypeConfiguration<ProjectCost>
{
    public void Configure(EntityTypeBuilder<ProjectCost> b)
    {
        b.ToTable("costs", t => t.HasCheckConstraint("ck_costs_bill", "amount <> 0 AND (billable OR bill_amount = 0)"));
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.Property(x => x.BillAmount).HasPrecision(19, 2);
        b.Property(x => x.SourceKey).HasMaxLength(100);
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.HasIndex(x => x.SourceKey).IsUnique().HasFilter("source_key IS NOT NULL");
        b.HasIndex(x => new { x.ProjectId, x.CostDate });
        b.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProjectTask>().WithMany().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProjectInvoiceConfiguration : IEntityTypeConfiguration<ProjectInvoice>
{
    public void Configure(EntityTypeBuilder<ProjectInvoice> b)
    {
        b.ToTable("invoices", t => t.HasCheckConstraint("ck_invoices_amount", "amount > 0"));
        b.Property(x => x.Reference).HasMaxLength(40);
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.HasIndex(x => new { x.ProjectId, x.Sequence }).IsUnique();
        b.HasIndex(x => x.Reference).IsUnique();
        b.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
