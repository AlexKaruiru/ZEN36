using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Reporting.Domain;

namespace Zen36.Modules.Reporting.Infrastructure.Configurations;

// Write-once and no-delete rules are hand-written SQL (db/postgres/migrations/rpt/002_rpt_guards.sql).
internal sealed class ReportRunConfiguration : IEntityTypeConfiguration<ReportRun>
{
    public void Configure(EntityTypeBuilder<ReportRun> b)
    {
        b.ToTable("report_runs");
        b.HasKey(x => x.Id);
        b.Property(x => x.ReportCode).HasMaxLength(100).IsRequired();
        b.Property(x => x.Format).HasMaxLength(20).IsRequired();
        b.Property(x => x.ParametersJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.RequestedBy).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Error).HasMaxLength(1000);
        b.Property(x => x.FileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength();
        b.HasIndex(x => new { x.RequestedBy, x.StartedAt });
        b.HasIndex(x => new { x.ReportCode, x.StartedAt });
        b.HasIndex(x => x.ScheduleId);
    }
}

internal sealed class ReportFileConfiguration : IEntityTypeConfiguration<ReportFile>
{
    public void Configure(EntityTypeBuilder<ReportFile> b)
    {
        b.ToTable("report_files");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("run_id").ValueGeneratedNever();
        b.Property(x => x.Content).IsRequired();
        b.HasOne<ReportRun>().WithOne().HasForeignKey<ReportFile>(x => x.Id).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReportScheduleConfiguration : IEntityTypeConfiguration<ReportSchedule>
{
    public void Configure(EntityTypeBuilder<ReportSchedule> b)
    {
        b.ToTable("report_schedules", t =>
            t.HasCheckConstraint("ck_report_schedules_day", "(frequency <> 'Weekly' OR day_of_week IS NOT NULL) AND (frequency <> 'Monthly' OR day_of_month BETWEEN 1 AND 28)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.ReportCode).HasMaxLength(100).IsRequired();
        b.Property(x => x.Format).HasMaxLength(20).IsRequired();
        b.Property(x => x.ParametersJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DayOfWeek).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Owner).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.IsActive, x.NextRunAt });
        b.HasIndex(x => x.Owner);
    }
}
