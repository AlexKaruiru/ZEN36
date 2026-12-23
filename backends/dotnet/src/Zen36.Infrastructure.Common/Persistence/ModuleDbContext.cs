using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Infrastructure.Common.Persistence;

/// <summary>
/// Base for every module's DbContext: puts all tables in the module's own schema, adds that schema's
/// audit_log table, and hides soft-deleted rows from every query.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>PostgreSQL schema this module owns, e.g. "ledger".</summary>
    protected abstract string Schema { get; }

    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AuditLogEntry>(b =>
        {
            b.ToTable("audit_log");
            b.HasKey(x => x.Id);
            b.Property(x => x.EntityType).HasMaxLength(100);
            b.Property(x => x.Action).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.ChangedBy).HasMaxLength(100);
            b.Property(x => x.OldValues).HasColumnType("jsonb");
            b.Property(x => x.NewValues).HasColumnType("jsonb");
            b.Property(x => x.TraceId).HasMaxLength(64);
            b.HasIndex(x => new { x.EntityType, x.EntityId });
            b.HasIndex(x => x.ChangedAt);
        });

        ConfigureModel(modelBuilder);
        ApplyAuditConventions(modelBuilder);
    }

    /// <summary>
    /// Times are stored in UTC: PostgreSQL's timestamptz only takes offset 0 from Npgsql, and clients send local times
    /// (Nairobi +03:00). Same instant, so nothing about the meaning changes.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    /// <summary>The module's own entity configuration.</summary>
    protected abstract void ConfigureModel(ModelBuilder modelBuilder);

    private static void ApplyAuditConventions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(t => t.BaseType is null))
        {
            var clr = entityType.ClrType;

            if (typeof(IAuditable).IsAssignableFrom(clr))
            {
                modelBuilder.Entity(clr).Property(nameof(IAuditable.CreatedBy)).HasMaxLength(100).IsRequired();
                modelBuilder.Entity(clr).Property(nameof(IAuditable.ModifiedBy)).HasMaxLength(100);
                modelBuilder.Entity(clr).Ignore(nameof(AuditableEntity.LastChangedBy));
            }

            if (typeof(ISoftDeletable).IsAssignableFrom(clr))
            {
                modelBuilder.Entity(clr).Property(nameof(ISoftDeletable.DeletedBy)).HasMaxLength(100);
                var p = Expression.Parameter(clr, "e");
                var notDeleted = Expression.Not(Expression.Property(p, nameof(ISoftDeletable.IsDeleted)));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(notDeleted, p));
            }

            if (typeof(ApprovableEntity).IsAssignableFrom(clr))
            {
                modelBuilder.Entity(clr).Property(nameof(ApprovableEntity.Status)).HasConversion<string>().HasMaxLength(20);
                modelBuilder.Entity(clr).Property(nameof(ApprovableEntity.Maker)).HasMaxLength(100);
                modelBuilder.Entity(clr).Property(nameof(ApprovableEntity.VerifiedBy)).HasMaxLength(100);
                modelBuilder.Entity(clr).Property(nameof(ApprovableEntity.VerifierRemarks)).HasMaxLength(ApprovableEntity.RemarksMaxLength);
            }
        }
    }
}

/// <summary>Writes any DateTimeOffset as the same instant in UTC.</summary>
public sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);
