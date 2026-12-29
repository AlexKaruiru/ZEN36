using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure.Configurations;

internal sealed class DepartureConfiguration : IEntityTypeConfiguration<Departure>
{
    public void Configure(EntityTypeBuilder<Departure> b)
    {
        b.ToTable("departures", t => t.HasCheckConstraint("ck_departures_dates", "last_day >= notice_on AND (hold_from IS NULL OR (EXTRACT(DAY FROM hold_from) = 1 AND hold_from <= last_day))"));
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.EmployeeName).HasMaxLength(200).IsRequired();
        b.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(Departure.MaxText);
        b.Property(x => x.ClearedBy).HasMaxLength(100);
        b.Property(x => x.WithdrawnBy).HasMaxLength(100);
        b.Property(x => x.WithdrawReason).HasMaxLength(Departure.MaxText);
        b.Ignore(x => x.ChargesTotal);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.EmployeeId).IsUnique().HasFilter("withdrawn_at IS NULL");
        b.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.DepartureId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class ClearanceItemConfiguration : IEntityTypeConfiguration<ClearanceItem>
{
    public void Configure(EntityTypeBuilder<ClearanceItem> b)
    {
        b.ToTable("clearance_items", t => t.HasCheckConstraint("ck_clearance_items_amount", "(state = 'Charged') = (amount > 0) AND amount >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: lines added to a saved parent are inserts
        b.Property(x => x.Area).HasMaxLength(50).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
        b.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(19, 4);
        b.Property(x => x.Note).HasMaxLength(Departure.MaxText);
        b.Property(x => x.DecidedBy).HasMaxLength(100);
        b.HasIndex(x => new { x.DepartureId, x.LineNo }).IsUnique();
    }
}

internal sealed class ClearanceCheckConfiguration : IEntityTypeConfiguration<ClearanceCheck>
{
    public void Configure(EntityTypeBuilder<ClearanceCheck> b)
    {
        b.ToTable("clearance_checks");
        b.Property(x => x.Area).HasMaxLength(50).IsRequired();
        b.Property(x => x.Name).HasMaxLength(150).IsRequired();
    }
}
