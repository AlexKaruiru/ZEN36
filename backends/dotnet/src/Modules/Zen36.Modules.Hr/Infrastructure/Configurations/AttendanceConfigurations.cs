using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure.Configurations;

internal sealed class WorkDayConfiguration : IEntityTypeConfiguration<WorkDay>
{
    public void Configure(EntityTypeBuilder<WorkDay> b)
    {
        b.ToTable("work_days", t => t.HasCheckConstraint("ck_work_days_times", "(from_time IS NULL AND to_time IS NULL) OR from_time < to_time"));
        b.Property(x => x.Day).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => x.Day).IsUnique();
    }
}

internal sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> b)
    {
        b.ToTable("holidays");
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Date); // not unique: a renamed day is a delete and an insert in one save
    }
}

internal sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> b)
    {
        b.ToTable("leave_types", t => t.HasCheckConstraint("ck_leave_types_days", "(days_per_year IS NULL OR days_per_year > 0) AND carry_over_days >= 0"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.DaysPerYear).HasPrecision(7, 2);
        b.Property(x => x.CarryOverDays).HasPrecision(7, 2);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> b)
    {
        b.ToTable("leave_requests", t => t.HasCheckConstraint(
            "ck_leave_requests_days", "from_date <= to_date AND days > 0 AND (portion = 1 OR (portion IN (0.25, 0.5, 0.75) AND from_date = to_date))"));
        b.Ignore(x => x.Counts);
        b.Ignore(x => x.IsGiven);
        b.Property(x => x.Number).HasMaxLength(20);
        b.Property(x => x.EmployeeCode).HasMaxLength(20);
        b.Property(x => x.EmployeeName).HasMaxLength(200);
        b.Property(x => x.TypeName).HasMaxLength(100);
        b.Property(x => x.Portion).HasPrecision(3, 2);
        b.Property(x => x.Days).HasPrecision(7, 2);
        b.Property(x => x.Reason).HasMaxLength(LeaveRequest.MaxText);
        b.Property(x => x.CancelledBy).HasMaxLength(100);
        b.Property(x => x.CancelReason).HasMaxLength(LeaveRequest.MaxText);
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.EmployeeId, x.FromDate });
        b.HasIndex(x => x.FromDate);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LeaveType>().WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LeaveAdjustmentConfiguration : IEntityTypeConfiguration<LeaveAdjustment>
{
    public void Configure(EntityTypeBuilder<LeaveAdjustment> b)
    {
        b.ToTable("leave_adjustments");
        b.Property(x => x.Days).HasPrecision(7, 2);
        b.Property(x => x.Reason).HasMaxLength(LeaveRequest.MaxText);
        b.HasIndex(x => new { x.EmployeeId, x.TypeId, x.Year }).IsUnique().HasFilter("is_carry_over");
        b.HasIndex(x => x.Year);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LeaveType>().WithMany().HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WorkPlaceConfiguration : IEntityTypeConfiguration<WorkPlace>
{
    public void Configure(EntityTypeBuilder<WorkPlace> b)
    {
        b.ToTable("work_places", t => t.HasCheckConstraint("ck_work_places_point", "(latitude IS NULL) = (longitude IS NULL) AND radius_meters > 0"));
        b.Ignore(x => x.Point);
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.ScanSecret).HasMaxLength(64);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ClockDeviceConfiguration : IEntityTypeConfiguration<ClockDevice>
{
    public void Configure(EntityTypeBuilder<ClockDevice> b)
    {
        b.ToTable("clock_devices");
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.KeyHash).HasMaxLength(64);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<WorkPlace>().WithMany().HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClockPinConfiguration : IEntityTypeConfiguration<ClockPin>
{
    public void Configure(EntityTypeBuilder<ClockPin> b)
    {
        b.ToTable("clock_pins");
        b.Property(x => x.Hash).HasMaxLength(64);
        b.HasIndex(x => x.EmployeeId).IsUnique();
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClockEventConfiguration : IEntityTypeConfiguration<ClockEvent>
{
    public void Configure(EntityTypeBuilder<ClockEvent> b)
    {
        b.ToTable("clock_events");
        b.Property(x => x.At).HasColumnName("clocked_at");
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(5);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.ExternalId).HasMaxLength(100);
        b.Property(x => x.Note).HasMaxLength(300);
        b.Property(x => x.VoidedBy).HasMaxLength(100);
        b.Property(x => x.VoidReason).HasMaxLength(300);
        b.HasIndex(x => new { x.EmployeeId, x.At });
        b.HasIndex(x => x.Day);
        b.HasIndex(x => new { x.DeviceId, x.ExternalId }).IsUnique().HasFilter("external_id IS NOT NULL");
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkPlace>().WithMany().HasForeignKey(x => x.PlaceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClockDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AttendanceNoteConfiguration : IEntityTypeConfiguration<AttendanceNote>
{
    public void Configure(EntityTypeBuilder<AttendanceNote> b)
    {
        b.ToTable("attendance_notes");
        b.Property(x => x.Mark).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(300);
        b.HasIndex(x => new { x.EmployeeId, x.Day }).IsUnique();
        b.HasIndex(x => x.Day);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
