using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Education.Domain;

namespace Zen36.Modules.Education.Infrastructure;

// No-delete and freeze triggers are hand-written SQL (db/postgres/migrations/edu/002_edu_guards.sql).
internal sealed class TermConfiguration : IEntityTypeConfiguration<Term>
{
    public void Configure(EntityTypeBuilder<Term> b)
    {
        b.ToTable("terms", t => t.HasCheckConstraint("ck_terms_valid", "number BETWEEN 1 AND 4 AND end_date >= start_date"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => new { x.Year, x.Number }).IsUnique();
    }
}

internal sealed class GradeConfiguration : IEntityTypeConfiguration<Grade>
{
    public void Configure(EntityTypeBuilder<Grade> b)
    {
        b.ToTable("grades");
        b.Property(x => x.Code).HasMaxLength(10);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ClassStreamConfiguration : IEntityTypeConfiguration<ClassStream>
{
    public void Configure(EntityTypeBuilder<ClassStream> b)
    {
        b.ToTable("streams");
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(50);
        b.Property(x => x.Campus).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => new { x.GradeId, x.Name }).IsUnique();
        b.HasOne<Grade>().WithMany().HasForeignKey(x => x.GradeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> b)
    {
        b.ToTable("subjects");
        b.Property(x => x.Code).HasMaxLength(10);
        b.Property(x => x.Department).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class TeachingAssignmentConfiguration : IEntityTypeConfiguration<TeachingAssignment>
{
    public void Configure(EntityTypeBuilder<TeachingAssignment> b)
    {
        b.ToTable("teaching_assignments");
        b.Property(x => x.StaffNo).HasMaxLength(20);
        b.Property(x => x.TeacherName).HasMaxLength(150);
        b.Property(x => x.UserName).HasMaxLength(100);
        b.HasIndex(x => new { x.Year, x.StreamId, x.SubjectId }).IsUnique().AreNullsDistinct(false);
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> b)
    {
        b.ToTable("students", t => t.HasCheckConstraint("ck_students_left", "(status = 'Active') = (left_on IS NULL)"));
        b.Property(x => x.AdmissionNo).HasMaxLength(12);
        b.Property(x => x.FirstName).HasMaxLength(60);
        b.Property(x => x.LastName).HasMaxLength(60);
        b.Property(x => x.OtherNames).HasMaxLength(100);
        b.Property(x => x.Gender).HasMaxLength(1);
        b.Property(x => x.GuardianName).HasMaxLength(150);
        b.Property(x => x.GuardianPhone).HasMaxLength(30);
        b.Property(x => x.GuardianEmail).HasMaxLength(200);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CustomerCode).HasMaxLength(20);
        b.Ignore(x => x.FullName);
        b.HasIndex(x => x.AdmissionNo).IsUnique();
        b.HasIndex(x => x.CustomerCode).IsUnique();
    }
}

internal sealed class EnrolmentConfiguration : IEntityTypeConfiguration<Enrolment>
{
    public void Configure(EntityTypeBuilder<Enrolment> b)
    {
        b.ToTable("enrolments");
        b.HasIndex(x => new { x.StudentId, x.Year }).IsUnique();
        b.HasIndex(x => new { x.Year, x.StreamId });
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class GradingScaleConfiguration : IEntityTypeConfiguration<GradingScale>
{
    public void Configure(EntityTypeBuilder<GradingScale> b)
    {
        b.ToTable("grading_scales");
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasMany(x => x.Bands).WithOne().HasForeignKey(x => x.ScaleId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Bands).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class GradeBandConfiguration : IEntityTypeConfiguration<GradeBand>
{
    public void Configure(EntityTypeBuilder<GradeBand> b)
    {
        b.ToTable("grade_bands", t => t.HasCheckConstraint("ck_grade_bands_range", "min BETWEEN 0 AND 100 AND points >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new lines on a tracked parent are inserts
        b.Property(x => x.Min).HasPrecision(5, 2);
        b.Property(x => x.Grade).HasMaxLength(5);
        b.Property(x => x.Points).HasPrecision(5, 2);
        b.Property(x => x.Remark).HasMaxLength(100);
        b.HasIndex(x => new { x.ScaleId, x.Min }).IsUnique();
    }
}

internal sealed class ExamConfiguration : IEntityTypeConfiguration<Exam>
{
    public void Configure(EntityTypeBuilder<Exam> b)
    {
        b.ToTable("exams", t => t.HasCheckConstraint("ck_exams_out_of", "out_of > 0 AND out_of <= 1000"));
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.OutOf).HasPrecision(7, 2);
        b.Property(x => x.ScaleCode).HasMaxLength(20);
        b.Property(x => x.PublishedBy).HasMaxLength(100);
        b.Ignore(x => x.IsPublished);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasIndex(x => x.Year);
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MarkConfiguration : IEntityTypeConfiguration<Mark>
{
    public void Configure(EntityTypeBuilder<Mark> b)
    {
        b.ToTable("marks", t => t.HasCheckConstraint("ck_marks_score", "score >= 0"));
        b.Property(x => x.Score).HasPrecision(7, 2);
        b.HasIndex(x => new { x.ExamId, x.StudentId, x.SubjectId }).IsUnique();
        b.HasIndex(x => x.StudentId);
        b.HasOne<Exam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CombinationConfiguration : IEntityTypeConfiguration<Combination>
{
    public void Configure(EntityTypeBuilder<Combination> b)
    {
        b.ToTable("combinations");
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.ScaleCode).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Parts).WithOne().HasForeignKey(x => x.CombinationId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Parts).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class CombinationPartConfiguration : IEntityTypeConfiguration<CombinationPart>
{
    public void Configure(EntityTypeBuilder<CombinationPart> b)
    {
        b.ToTable("combination_parts", t => t.HasCheckConstraint("ck_combination_parts_weight", "weight > 0 AND weight <= 100"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new lines on a tracked parent are inserts
        b.Property(x => x.Weight).HasPrecision(5, 2);
        b.HasIndex(x => new { x.CombinationId, x.ExamId }).IsUnique();
        b.HasOne<Exam>().WithMany().HasForeignKey(x => x.ExamId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FeeStructureConfiguration : IEntityTypeConfiguration<FeeStructure>
{
    public void Configure(EntityTypeBuilder<FeeStructure> b)
    {
        b.ToTable("fee_structures");
        b.Ignore(x => x.Total);
        b.HasIndex(x => new { x.TermId, x.GradeId }).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Grade>().WithMany().HasForeignKey(x => x.GradeId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.StructureId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class FeeLineConfiguration : IEntityTypeConfiguration<FeeLine>
{
    public void Configure(EntityTypeBuilder<FeeLine> b)
    {
        b.ToTable("fee_lines", t => t.HasCheckConstraint("ck_fee_lines_amount", "amount > 0"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new lines on a tracked parent are inserts
        b.Property(x => x.Description).HasMaxLength(200);
        b.Property(x => x.IncomeAccountCode).HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(19, 2);
    }
}

internal sealed class FeeBillingConfiguration : IEntityTypeConfiguration<FeeBilling>
{
    public void Configure(EntityTypeBuilder<FeeBilling> b)
    {
        b.ToTable("fee_billings", t => t.HasCheckConstraint("ck_fee_billings_sequence", "sequence >= 1"));
        b.Property(x => x.InvoiceNumber).HasMaxLength(30);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.Property(x => x.Discount).HasPrecision(19, 2);
        b.Property(x => x.FixedDiscount).HasPrecision(19, 2);
        b.Property(x => x.Sequence).HasDefaultValue(1);
        b.HasIndex(x => new { x.TermId, x.StudentId, x.Sequence }).IsUnique();
        b.HasMany(x => x.Items).WithOne().HasForeignKey(x => x.BillingId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DormitoryConfiguration : IEntityTypeConfiguration<Dormitory>
{
    public void Configure(EntityTypeBuilder<Dormitory> b)
    {
        b.ToTable("dormitories", t => t.HasCheckConstraint("ck_dormitories_capacity", "capacity BETWEEN 1 AND 2000"));
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Gender).HasMaxLength(1);
        b.Property(x => x.Campus).HasMaxLength(20);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class BoardingAllocationConfiguration : IEntityTypeConfiguration<BoardingAllocation>
{
    public void Configure(EntityTypeBuilder<BoardingAllocation> b)
    {
        b.ToTable("boarding_allocations");
        b.Property(x => x.BedNo).HasMaxLength(10);
        b.HasIndex(x => new { x.StudentId, x.TermId }).IsUnique();
        b.HasIndex(x => new { x.TermId, x.DormitoryId, x.BedNo }).IsUnique().HasFilter("bed_no IS NOT NULL");
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Dormitory>().WithMany().HasForeignKey(x => x.DormitoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExeatConfiguration : IEntityTypeConfiguration<Exeat>
{
    public void Configure(EntityTypeBuilder<Exeat> b)
    {
        b.ToTable("exeats", t => t.HasCheckConstraint("ck_exeats_times", "expected_back > left_at AND (returned_at IS NULL OR returned_at >= left_at)"));
        b.Property(x => x.Reason).HasMaxLength(200);
        b.Property(x => x.CollectedBy).HasMaxLength(150);
        b.HasIndex(x => x.StudentId).IsUnique().HasFilter("returned_at IS NULL").HasDatabaseName("ux_exeats_one_open");
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DutyRosterConfiguration : IEntityTypeConfiguration<DutyRoster>
{
    public void Configure(EntityTypeBuilder<DutyRoster> b)
    {
        b.ToTable("duty_rosters", t => t.HasCheckConstraint("ck_duty_rosters_valid", "teachers_per_slot BETWEEN 1 AND 20 AND end_date >= start_date"));
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.SlotLength).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DutyAssignmentConfiguration : IEntityTypeConfiguration<DutyAssignment>
{
    public void Configure(EntityTypeBuilder<DutyAssignment> b)
    {
        b.ToTable("duty_assignments", t => t.HasCheckConstraint("ck_duty_assignments_dates", "to_date >= from_date"));
        b.Property(x => x.StaffNo).HasMaxLength(20);
        b.Property(x => x.TeacherName).HasMaxLength(150);
        b.HasIndex(x => new { x.RosterId, x.FromDate, x.StaffNo }).IsUnique();
        b.HasIndex(x => new { x.FromDate, x.ToDate });
        b.HasOne<DutyRoster>().WithMany().HasForeignKey(x => x.RosterId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TimetableConfiguration : IEntityTypeConfiguration<Timetable>
{
    public void Configure(EntityTypeBuilder<Timetable> b)
    {
        b.ToTable("timetables", t => t.HasCheckConstraint("ck_timetables_shape", "days_per_week BETWEEN 1 AND 6 AND periods_per_day BETWEEN 1 AND 14"));
        b.Property(x => x.Code).HasMaxLength(30);
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TimetableRequirementConfiguration : IEntityTypeConfiguration<TimetableRequirement>
{
    public void Configure(EntityTypeBuilder<TimetableRequirement> b)
    {
        b.ToTable("timetable_requirements", t => t.HasCheckConstraint("ck_timetable_requirements_lessons", "lessons_per_week BETWEEN 1 AND 40"));
        b.HasIndex(x => new { x.TimetableId, x.StreamId, x.SubjectId }).IsUnique();
        b.HasOne<Timetable>().WithMany().HasForeignKey(x => x.TimetableId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TeacherUnavailabilityConfiguration : IEntityTypeConfiguration<TeacherUnavailability>
{
    public void Configure(EntityTypeBuilder<TeacherUnavailability> b)
    {
        b.ToTable("teacher_unavailability");
        b.Property(x => x.StaffNo).HasMaxLength(20);
        b.HasIndex(x => new { x.TimetableId, x.StaffNo, x.Day, x.Period }).IsUnique().AreNullsDistinct(false);
        b.HasOne<Timetable>().WithMany().HasForeignKey(x => x.TimetableId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TimetableLessonConfiguration : IEntityTypeConfiguration<TimetableLesson>
{
    public void Configure(EntityTypeBuilder<TimetableLesson> b)
    {
        b.ToTable("timetable_lessons", t => t.HasCheckConstraint("ck_timetable_lessons_slot", "day BETWEEN 1 AND 6 AND period BETWEEN 1 AND 14"));
        b.Property(x => x.StaffNo).HasMaxLength(20);
        b.Property(x => x.TeacherName).HasMaxLength(150);
        b.HasIndex(x => new { x.TimetableId, x.Day, x.Period, x.StreamId }).IsUnique();
        b.HasIndex(x => new { x.TimetableId, x.Day, x.Period, x.StaffNo }).IsUnique();
        b.HasOne<Timetable>().WithMany().HasForeignKey(x => x.TimetableId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class LessonCoverConfiguration : IEntityTypeConfiguration<LessonCover>
{
    public void Configure(EntityTypeBuilder<LessonCover> b)
    {
        b.ToTable("lesson_covers");
        b.Property(x => x.AbsentStaffNo).HasMaxLength(20);
        b.Property(x => x.CoverStaffNo).HasMaxLength(20);
        b.Property(x => x.CoverName).HasMaxLength(150);
        b.HasIndex(x => new { x.TimetableId, x.Date, x.Period, x.StreamId }).IsUnique();
        b.HasIndex(x => new { x.TimetableId, x.Date, x.Period, x.CoverStaffNo }).IsUnique().HasFilter("cover_staff_no IS NOT NULL");
        b.HasOne<Timetable>().WithMany().HasForeignKey(x => x.TimetableId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FeeBillingItemConfiguration : IEntityTypeConfiguration<FeeBillingItem>
{
    public void Configure(EntityTypeBuilder<FeeBillingItem> b)
    {
        b.ToTable("fee_billing_items", t => t.HasCheckConstraint("ck_fee_billing_items_charged", "charged >= 0"));
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Description).HasMaxLength(200);
        b.Property(x => x.Charged).HasPrecision(19, 2);
    }
}

internal sealed class FeeOptInConfiguration : IEntityTypeConfiguration<FeeOptIn>
{
    public void Configure(EntityTypeBuilder<FeeOptIn> b)
    {
        b.ToTable("fee_opt_ins");
        b.Property(x => x.Item).HasMaxLength(200);
        b.HasIndex(x => new { x.TermId, x.StudentId, x.Item }).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BursaryConfiguration : IEntityTypeConfiguration<Bursary>
{
    public void Configure(EntityTypeBuilder<Bursary> b)
    {
        b.ToTable("bursaries", t => t.HasCheckConstraint("ck_bursaries_one_kind",
            "(percent IS NULL) <> (amount IS NULL) AND (percent IS NULL OR (percent > 0 AND percent <= 100)) AND (amount IS NULL OR amount > 0)"));
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Percent).HasPrecision(5, 2);
        b.Property(x => x.Amount).HasPrecision(19, 2);
        b.HasIndex(x => new { x.TermId, x.StudentId, x.Name }).IsUnique();
        b.HasOne<Term>().WithMany().HasForeignKey(x => x.TermId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AttendanceMarkConfiguration : IEntityTypeConfiguration<AttendanceMark>
{
    public void Configure(EntityTypeBuilder<AttendanceMark> b)
    {
        b.ToTable("attendance_marks", t => t.HasCheckConstraint("ck_attendance_marks_status", "status BETWEEN 1 AND 4"));
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.TakenBy).HasMaxLength(100);
        b.HasIndex(x => new { x.Date, x.StudentId }).IsUnique();
        b.HasIndex(x => new { x.StreamId, x.Date });
        b.HasOne<ClassStream>().WithMany().HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
