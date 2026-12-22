using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Options;
using Npgsql;
using Zen36.Modules.Banking.Application;
using Zen36.Modules.Banking.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Banking.Infrastructure;

internal sealed class EfBankingRepository(BankingDbContext db) : IBankingRepository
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

internal sealed class EfBankingUnitOfWork(BankingDbContext db) : IBankingUnitOfWork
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

/// <summary>Off or Simulate until a product adapter (T24, Flexcube, Finacle, BR.NET...) is installed.</summary>
internal sealed class ConfiguredCoreBankingGateway(IOptions<BankingOptions> options) : ICoreBankingGateway
{
    public bool Enabled => string.Equals(options.Value.Gateway.Mode, "Simulate", StringComparison.OrdinalIgnoreCase);

    public Task<Result<string>> ApplyAsync(CoreAccessCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Enabled ? Result<string>.Success(command.CoreUserId ?? $"SIM-{command.StaffCode}") : Result<string>.Failure(BnkErrors.GatewayOff));
}

internal sealed class BranchMapConfiguration : IEntityTypeConfiguration<BranchMap>
{
    public void Configure(EntityTypeBuilder<BranchMap> b)
    {
        b.ToTable("branch_maps");
        b.Property(x => x.OrgUnitCode).HasMaxLength(30);
        b.Property(x => x.CoreBranchCode).HasMaxLength(20);
        b.HasIndex(x => x.OrgUnitCode).IsUnique();
    }
}

internal sealed class RoleMapConfiguration : IEntityTypeConfiguration<RoleMap>
{
    public void Configure(EntityTypeBuilder<RoleMap> b)
    {
        b.ToTable("role_maps");
        b.Property(x => x.JobTitle).HasMaxLength(100);
        b.Property(x => x.Department).HasMaxLength(100);
        b.Property(x => x.Roles).HasMaxLength(700);
        b.HasIndex(x => new { x.JobTitle, x.Department }).IsUnique().AreNullsDistinct(false);
    }
}

internal sealed class GlMapConfiguration : IEntityTypeConfiguration<GlMap>
{
    public void Configure(EntityTypeBuilder<GlMap> b)
    {
        b.ToTable("gl_maps");
        b.Property(x => x.CoreAccount).HasMaxLength(40);
        b.Property(x => x.AccountCode).HasMaxLength(20);
        b.HasIndex(x => x.CoreAccount).IsUnique();
    }
}

internal sealed class CoreUserConfiguration : IEntityTypeConfiguration<CoreUser>
{
    public void Configure(EntityTypeBuilder<CoreUser> b)
    {
        b.ToTable("core_users");
        b.Property(x => x.StaffCode).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.CoreUserId).HasMaxLength(50);
        b.Property(x => x.CoreBranchCode).HasMaxLength(20);
        b.Property(x => x.Roles).HasMaxLength(700);
        b.HasIndex(x => x.StaffCode).IsUnique();
        b.HasIndex(x => x.CoreUserId).IsUnique();
    }
}

internal sealed class AccessRequestConfiguration : IEntityTypeConfiguration<AccessRequest>
{
    public void Configure(EntityTypeBuilder<AccessRequest> b)
    {
        b.ToTable("access_requests");
        b.Ignore(x => x.IsOpen);
        b.Property(x => x.Number).HasMaxLength(20);
        b.Property(x => x.StaffCode).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.CoreBranchCode).HasMaxLength(20);
        b.Property(x => x.Roles).HasMaxLength(700);
        b.Property(x => x.Note).HasMaxLength(300);
        b.Property(x => x.RequestedBy).HasMaxLength(100);
        b.Property(x => x.ApprovedBy).HasMaxLength(100);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.CoreUserId).HasMaxLength(50);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.StaffCode).IsUnique().HasFilter("status IN (1, 2, 4)").HasDatabaseName("ux_access_requests_one_open");
        b.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}

internal sealed class CoreGlBatchConfiguration : IEntityTypeConfiguration<CoreGlBatch>
{
    public void Configure(EntityTypeBuilder<CoreGlBatch> b)
    {
        b.ToTable("gl_batches");
        b.Ignore(x => x.Debit);
        b.Ignore(x => x.Credit);
        b.Property(x => x.PostedBy).HasMaxLength(100);
        b.HasIndex(x => x.BusinessDate).IsUnique();
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class CoreGlLineConfiguration : IEntityTypeConfiguration<CoreGlLine>
{
    public void Configure(EntityTypeBuilder<CoreGlLine> b)
    {
        b.ToTable("gl_lines", t => t.HasCheckConstraint("ck_gl_lines_amounts", "debit >= 0 AND credit >= 0 AND debit + credit > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.Property(x => x.CoreAccount).HasMaxLength(40);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Debit).HasPrecision(19, 2);
        b.Property(x => x.Credit).HasPrecision(19, 2);
        b.HasIndex(x => new { x.BatchId, x.CoreAccount });
    }
}
