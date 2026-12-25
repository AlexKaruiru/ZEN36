using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Education.Domain;

public static class EduErrors
{
    public static Error Invalid(string message) => Error.Validation("edu.invalid", message);

    public static Error NotFound(string what, string key) => Error.NotFound("edu.not_found", $"{what} '{key}' was not found.");

    public static Error Exists(string what, string key) => Error.Conflict("edu.exists", $"{what} '{key}' already exists.");

    public static Error ExamNotOpen(string code) => Error.Rule("edu.exam_not_open", $"Exam {code} is published: marks are locked.");

    public static Error NotPublished(string code) => Error.Rule("edu.not_published", $"Results of {code} are not published yet.");

    public static Error NotYourClass(string subject, string stream) =>
        Error.Forbidden("edu.not_your_class", $"Only the teacher assigned to {subject} in {stream} (or an exam manager) can enter these marks.");

    public static Error StudentInactive(string admissionNo) => Error.Rule("edu.student_inactive", $"Student {admissionNo} has left or graduated.");

    public static readonly Error FeesNotConfigured = Error.Rule(
        "edu.fees_not_configured", "Set Education:CurrencyCode and Education:ReceivableAccountCode before billing fees.");

    public static Error StructureBilled(string term, string grade) =>
        Error.Rule("edu.structure_billed", $"Fees for {grade} in {term} are already billed: the structure cannot change.");

    public static Error InUse(string why) => Error.Rule("edu.in_use", $"{why}, so it cannot be removed.");

    internal static Result Code(string? value, int max, string what, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is 0 || normalized.Length > max || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '_'))
            ? Invalid($"{what}: 1 to {max} letters, digits, '-', '/' or '_'.")
            : Result.Success();
    }

    internal static Result Text(string? value, int max, string what) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Length > max ? Invalid($"{what}: 1 to {max} characters.") : Result.Success();
}

/// <summary>A school term ("2027-T1"). Exams and fee structures belong to a term; the year groups terms.</summary>
public sealed class Term : AuditableEntity
{
    private Term() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public int Year { get; private set; }

    public int Number { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public static Result<Term> Create(string code, int year, int number, string name, DateOnly start, DateOnly end)
    {
        if (EduErrors.Code(code, 20, "Term code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (year is < 2000 or > 2200 || number is < 1 or > 4 || end < start || EduErrors.Text(name, 100, "Term name").IsFailure)
        {
            return EduErrors.Invalid("Term: year 2000-2200, number 1-4, a name and an end date on or after the start.");
        }

        return new Term { Code = c, Year = year, Number = number, Name = name.Trim(), StartDate = start, EndDate = end };
    }

    public Result Change(string? name, DateOnly start, DateOnly end)
    {
        if (end < start || EduErrors.Text(name, 100, "Term name").IsFailure)
        {
            return EduErrors.Invalid("Term: a name and an end date on or after the start.");
        }

        (Name, StartDate, EndDate) = (name!.Trim(), start, end);
        return Result.Success();
    }
}

/// <summary>A class level, e.g. Grade 6. Level orders grades and drives promotion (level + 1).</summary>
public sealed class Grade : AuditableEntity
{
    private Grade() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public int Level { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<Grade> Create(string code, string name, int level)
    {
        if (EduErrors.Code(code, 10, "Grade code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        return level is < 0 or > 30 || EduErrors.Text(name, 100, "Grade name").IsFailure
            ? EduErrors.Invalid("Grade: a name and a level 0-30.")
            : new Grade { Code = c, Name = name.Trim(), Level = level };
    }

    public Result Change(string? name, int level, bool active)
    {
        if (level is < 0 or > 30 || EduErrors.Text(name, 100, "Grade name").IsFailure)
        {
            return EduErrors.Invalid("Grade: a name and a level 0-30.");
        }

        (Name, Level, IsActive) = (name!.Trim(), level, active);
        return Result.Success();
    }
}

/// <summary>A stream of a grade (Grade 6 East, Grade 6 West). Campus is an org unit code when Iam:Branches is on.</summary>
public sealed class ClassStream : AuditableEntity
{
    private ClassStream() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public Guid GradeId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Campus { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<ClassStream> Create(string code, Guid gradeId, string name, string? campus)
    {
        if (EduErrors.Code(code, 20, "Stream code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (EduErrors.Text(name, 50, "Stream name") is { IsFailure: true } badName)
        {
            return badName.Error;
        }

        return new ClassStream { Code = c, GradeId = gradeId, Name = name.Trim(), Campus = string.IsNullOrWhiteSpace(campus) ? null : campus.Trim().ToUpperInvariant() };
    }

    public Result Change(string? name, string? campus, bool active)
    {
        if (EduErrors.Text(name, 50, "Stream name") is { IsFailure: true } bad)
        {
            return bad;
        }

        (Name, Campus, IsActive) = (name!.Trim(), string.IsNullOrWhiteSpace(campus) ? null : campus.Trim().ToUpperInvariant(), active);
        return Result.Success();
    }
}

public sealed class Subject : AuditableEntity
{
    private Subject() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    /// <summary>Academic department (Sciences, Languages, Humanities...) for department timetables and reports.</summary>
    public string? Department { get; private set; }

    public static Result<Subject> Create(string code, string name, string? department = null)
    {
        if (EduErrors.Code(code, 10, "Subject code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (EduErrors.Text(name, 100, "Subject name").IsFailure || department?.Trim().Length > 50)
        {
            return EduErrors.Invalid("Subject: a name up to 100 characters, department up to 50.");
        }

        return new Subject { Code = c, Name = name.Trim(), Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim() };
    }

    public Result Change(string? name, string? department, bool active)
    {
        if (EduErrors.Text(name, 100, "Subject name").IsFailure || department?.Trim().Length > 50)
        {
            return EduErrors.Invalid("Subject: a name up to 100 characters, department up to 50.");
        }

        (Name, Department, IsActive) = (name!.Trim(), string.IsNullOrWhiteSpace(department) ? null : department.Trim(), active);
        return Result.Success();
    }
}

/// <summary>
/// Who teaches a subject in a stream for a year; SubjectId null = the class teacher. UserName (optional) is the
/// teacher's sign-in: then only they (or an exam manager) enter that stream's marks.
/// </summary>
public sealed class TeachingAssignment : AuditableEntity
{
    private TeachingAssignment() { } // EF Core

    public int Year { get; private set; }

    public Guid StreamId { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string StaffNo { get; private set; } = string.Empty;

    public string TeacherName { get; private set; } = string.Empty;

    public string? UserName { get; private set; }

    public static Result<TeachingAssignment> Create(int year, Guid streamId, Guid? subjectId, string staffNo, string teacherName, string? userName)
    {
        var a = new TeachingAssignment { Year = year, StreamId = streamId, SubjectId = subjectId };
        var set = a.Assign(staffNo, teacherName, userName);
        return set.IsFailure ? set.Error : a;
    }

    public Result Assign(string staffNo, string teacherName, string? userName)
    {
        if (EduErrors.Code(staffNo, 20, "Staff number", out var s) is { IsFailure: true } bad)
        {
            return bad;
        }

        if (EduErrors.Text(teacherName, 150, "Teacher name") is { IsFailure: true } badName)
        {
            return badName;
        }

        StaffNo = s;
        TeacherName = teacherName.Trim();
        UserName = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim().ToLowerInvariant();
        return Result.Success();
    }
}

public enum StudentStatus
{
    Active,
    Left,
    Graduated,
}

/// <summary>A student. AdmissionNo is the student ID; CustomerCode is the student's own AR account (per-student billing).</summary>
public sealed class Student : AuditableEntity
{
    private Student() { } // EF Core

    public string AdmissionNo { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string? OtherNames { get; private set; }

    public string? Gender { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? GuardianName { get; private set; }

    public string? GuardianPhone { get; private set; }

    public string? GuardianEmail { get; private set; }

    public DateOnly AdmittedOn { get; private set; }

    public StudentStatus Status { get; private set; }

    public DateOnly? LeftOn { get; private set; }

    public string CustomerCode { get; private set; } = string.Empty;

    public string FullName => string.Join(' ', new[] { FirstName, OtherNames, LastName }.Where(n => !string.IsNullOrWhiteSpace(n)));

    public static Result<Student> Admit(string admissionNo, string customerPrefix, DateOnly admittedOn, StudentDetails details)
    {
        if (EduErrors.Code(admissionNo, 12, "Admission number", out var adm) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var s = new Student { AdmissionNo = adm, AdmittedOn = admittedOn, Status = StudentStatus.Active, CustomerCode = (customerPrefix ?? string.Empty).Trim().ToUpperInvariant() + adm };
        var set = s.Update(details);
        return set.IsFailure ? set.Error : s;
    }

    public Result Update(StudentDetails d)
    {
        if (EduErrors.Text(d.FirstName, 60, "First name").IsFailure || EduErrors.Text(d.LastName, 60, "Last name").IsFailure
            || d.OtherNames?.Length > 100 || d.GuardianName?.Length > 150 || d.GuardianPhone?.Length > 30 || d.GuardianEmail?.Length > 200
            || d.Gender is not (null or "M" or "F"))
        {
            return EduErrors.Invalid("Student: first and last name up to 60 characters, gender M or F, guardian name 150, phone 30, e-mail 200.");
        }

        (FirstName, LastName, OtherNames, Gender, DateOfBirth) = (d.FirstName.Trim(), d.LastName.Trim(), Blank(d.OtherNames), d.Gender, d.DateOfBirth);
        (GuardianName, GuardianPhone, GuardianEmail) = (Blank(d.GuardianName), Blank(d.GuardianPhone), Blank(d.GuardianEmail));
        return Result.Success();
    }

    public Result Leave(StudentStatus status, DateOnly on)
    {
        if (Status != StudentStatus.Active || status == StudentStatus.Active || on < AdmittedOn)
        {
            return EduErrors.Invalid("Only an active student can leave or graduate, on or after the admission date.");
        }

        (Status, LeftOn) = (status, on);
        return Result.Success();
    }

    private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}

public sealed record StudentDetails(
    string FirstName, string LastName, string? OtherNames, string? Gender, DateOnly? DateOfBirth, string? GuardianName, string? GuardianPhone, string? GuardianEmail);

/// <summary>The stream a student is in for a year. Results rank students by these rows.</summary>
public sealed class Enrolment : Entity
{
    private Enrolment() { } // EF Core

    public Enrolment(Guid studentId, int year, Guid streamId) => (StudentId, Year, StreamId) = (studentId, year, streamId);

    public Guid StudentId { get; private set; }

    public int Year { get; private set; }

    public Guid StreamId { get; private set; }

    public void MoveTo(Guid streamId) => StreamId = streamId;
}

/// <summary>Grade bands, e.g. 80+ A (12 points), 75+ A- (11). Score is a percentage.</summary>
public sealed class GradingScale : AuditableEntity
{
    private readonly List<GradeBand> bands = [];

    private GradingScale() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public IReadOnlyList<GradeBand> Bands => bands;

    public static Result<GradingScale> Create(string code, string name, IReadOnlyList<(decimal Min, string Grade, decimal Points, string? Remark)> bands)
    {
        if (EduErrors.Code(code, 20, "Scale code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (EduErrors.Text(name, 100, "Scale name").IsFailure || bands.Count == 0 || bands.Count > 20
            || bands.Any(b => b.Min is < 0 or > 100 || string.IsNullOrWhiteSpace(b.Grade) || b.Grade.Trim().Length > 5 || b.Points is < 0 or > 100 || b.Remark?.Length > 100)
            || bands.Select(b => b.Min).Distinct().Count() != bands.Count || bands.All(b => b.Min != 0))
        {
            return EduErrors.Invalid("Scale: a name and 1-20 bands with distinct minimums 0-100 (one starting at 0), grade up to 5 characters, points 0-100.");
        }

        var scale = new GradingScale { Code = c, Name = name.Trim() };
        scale.bands.AddRange(bands.OrderByDescending(b => b.Min).Select(b => new GradeBand(scale.Id, b.Min, b.Grade.Trim(), b.Points, b.Remark?.Trim())));
        return scale;
    }

    public GradeBand For(decimal score) => bands.OrderByDescending(b => b.Min).First(b => score >= b.Min);
}

public sealed class GradeBand : Entity
{
    private GradeBand() { } // EF Core

    internal GradeBand(Guid scaleId, decimal min, string grade, decimal points, string? remark) =>
        (ScaleId, Min, Grade, Points, Remark) = (scaleId, min, grade, points, remark);

    public Guid ScaleId { get; private set; }

    public decimal Min { get; private set; }

    public string Grade { get; private set; } = string.Empty;

    public decimal Points { get; private set; }

    public string? Remark { get; private set; }
}

/// <summary>An exam sat in a term (CAT 1, mid-term, end-term). Marks are out of OutOf; Publish locks them and releases results.</summary>
public sealed class Exam : AuditableEntity
{
    private Exam() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Guid TermId { get; private set; }

    public int Year { get; private set; }

    public DateOnly SatOn { get; private set; }

    public decimal OutOf { get; private set; }

    public string ScaleCode { get; private set; } = string.Empty;

    public DateTimeOffset? PublishedAt { get; private set; }

    public string? PublishedBy { get; private set; }

    public bool IsPublished => PublishedAt is not null;

    public static Result<Exam> Create(string code, string name, Term term, DateOnly satOn, decimal outOf, string scaleCode)
    {
        if (EduErrors.Code(code, 30, "Exam code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (EduErrors.Text(name, 100, "Exam name").IsFailure || outOf is <= 0 or > 1000 || satOn < term.StartDate || satOn > term.EndDate)
        {
            return EduErrors.Invalid("Exam: a name, marks out of 1-1000 and a date inside the term.");
        }

        return new Exam { Code = c, Name = name.Trim(), TermId = term.Id, Year = term.Year, SatOn = satOn, OutOf = outOf, ScaleCode = scaleCode.Trim().ToUpperInvariant() };
    }

    public Result Change(string? name, Term term, DateOnly satOn, string scaleCode)
    {
        if (IsPublished)
        {
            return EduErrors.ExamNotOpen(Code);
        }

        if (EduErrors.Text(name, 100, "Exam name").IsFailure || satOn < term.StartDate || satOn > term.EndDate)
        {
            return EduErrors.Invalid("Exam: a name and a date inside the term.");
        }

        (Name, SatOn, ScaleCode) = (name!.Trim(), satOn, scaleCode.Trim().ToUpperInvariant());
        return Result.Success();
    }

    public Result Publish(string by, DateTimeOffset at)
    {
        if (IsPublished)
        {
            return EduErrors.ExamNotOpen(Code);
        }

        (PublishedAt, PublishedBy) = (at, by);
        return Result.Success();
    }

    /// <summary>Reopen for corrections (results are withdrawn until published again).</summary>
    public void Reopen() => (PublishedAt, PublishedBy) = (null, null);
}

/// <summary>One student's raw score in one subject of one exam (0..OutOf).</summary>
public sealed class Mark : AuditableEntity
{
    private Mark() { } // EF Core

    public Mark(Guid examId, Guid studentId, Guid subjectId, decimal score) => (ExamId, StudentId, SubjectId, Score) = (examId, studentId, subjectId, score);

    public Guid ExamId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid SubjectId { get; private set; }

    public decimal Score { get; private set; }

    public void Change(decimal score) => Score = score;
}

/// <summary>
/// Several exams weighted into one result: per term (TermId set, e.g. CAT 30% + end-term 70%) or per year (TermId
/// null, e.g. the three term combinations' exams). Weights total 100; a student who missed a part is averaged over the parts sat.
/// </summary>
public sealed class Combination : AuditableEntity
{
    private readonly List<CombinationPart> parts = [];

    private Combination() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public int Year { get; private set; }

    public Guid? TermId { get; private set; }

    public string ScaleCode { get; private set; } = string.Empty;

    public IReadOnlyList<CombinationPart> Parts => parts;

    public static Result<Combination> Create(string code, string name, int year, Term? term, string scaleCode, IReadOnlyList<(Exam Exam, decimal Weight)> parts)
    {
        if (EduErrors.Code(code, 30, "Combination code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (EduErrors.Text(name, 100, "Combination name").IsFailure || parts.Count is < 1 or > 20 || parts.Any(p => p.Weight <= 0)
            || parts.Sum(p => p.Weight) != 100 || parts.Select(p => p.Exam.Id).Distinct().Count() != parts.Count)
        {
            return EduErrors.Invalid("Combination: a name and 1-20 different exams whose weights add up to 100.");
        }

        if (parts.Any(p => p.Exam.Year != year || (term is not null && p.Exam.TermId != term.Id)))
        {
            return EduErrors.Invalid("Every exam must be in the combination's year (and term, for a term combination).");
        }

        var combo = new Combination { Code = c, Name = name.Trim(), Year = year, TermId = term?.Id, ScaleCode = scaleCode.Trim().ToUpperInvariant() };
        combo.parts.AddRange(parts.Select(p => new CombinationPart(combo.Id, p.Exam.Id, p.Weight)));
        return combo;
    }
}

public sealed class CombinationPart : Entity
{
    private CombinationPart() { } // EF Core

    internal CombinationPart(Guid combinationId, Guid examId, decimal weight) => (CombinationId, ExamId, Weight) = (combinationId, examId, weight);

    public Guid CombinationId { get; private set; }

    public Guid ExamId { get; private set; }

    public decimal Weight { get; private set; }
}

/// <summary>What a grade pays in a term. Locked once billed.</summary>
public sealed class FeeStructure : AuditableEntity
{
    private readonly List<FeeLine> lines = [];

    private FeeStructure() { } // EF Core

    public Guid TermId { get; private set; }

    public Guid GradeId { get; private set; }

    public bool Billed { get; private set; }

    public IReadOnlyList<FeeLine> Lines => lines;

    public decimal Total => lines.Sum(l => l.Amount);

    public static Result<FeeStructure> Create(Guid termId, Guid gradeId, IReadOnlyList<(string Description, string IncomeAccountCode, decimal Amount, bool BoardersOnly, bool Optional)> lines)
    {
        var s = new FeeStructure { TermId = termId, GradeId = gradeId };
        var set = s.Replace(lines);
        return set.IsFailure ? set.Error : s;
    }

    public Result Replace(IReadOnlyList<(string Description, string IncomeAccountCode, decimal Amount, bool BoardersOnly, bool Optional)> newLines)
    {
        if (newLines.Count is < 1 or > 50 || newLines.Any(l => EduErrors.Text(l.Description, 200, "Fee").IsFailure
            || string.IsNullOrWhiteSpace(l.IncomeAccountCode) || l.IncomeAccountCode.Trim().Length > 20 || l.Amount <= 0 || decimal.Round(l.Amount, 2) != l.Amount)
            || newLines.Select(l => l.Description.Trim().ToUpperInvariant()).Distinct().Count() != newLines.Count)
        {
            return EduErrors.Invalid("Fee structure: 1-50 lines, each with a description, an income account and an amount above 0 (2 decimals); descriptions unique.");
        }

        lines.Clear();
        lines.AddRange(newLines.Select(l => new FeeLine(Id, l.Description.Trim(), l.IncomeAccountCode.Trim(), l.Amount, l.BoardersOnly, l.Optional)));
        return Result.Success();
    }

    public void MarkBilled() => Billed = true;
}

public sealed class FeeLine : Entity
{
    private FeeLine() { } // EF Core

    internal FeeLine(Guid structureId, string description, string incomeAccountCode, decimal amount, bool boardersOnly, bool optional) =>
        (StructureId, Description, IncomeAccountCode, Amount, BoardersOnly, Optional) = (structureId, description, incomeAccountCode, amount, boardersOnly, optional);

    public Guid StructureId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    /// <summary>Charged only to students with a boarding allocation in the term (boarding fee, meals for boarders).</summary>
    public bool BoardersOnly { get; private set; }

    /// <summary>Charged only to students opted in for the term (transport, lunch, trips): see <see cref="FeeOptIn"/>.</summary>
    public bool Optional { get; private set; }

    public string Key => Description.ToUpperInvariant();
}

/// <summary>
/// One fee invoice of a student for a term. The first carries the structure; later ones (Sequence 2, 3...) only the lines the
/// student came to owe after it (became a boarder, opted into transport). Items say which lines each one charged.
/// </summary>
public sealed class FeeBilling : AuditableEntity
{
    private readonly List<FeeBillingItem> items = [];

    private FeeBilling() { } // EF Core

    public FeeBilling(Guid termId, Guid studentId, int sequence, string invoiceNumber, decimal amount, decimal discount, decimal fixedDiscount,
        IEnumerable<(string Description, decimal Charged)> charged)
    {
        (TermId, StudentId, Sequence, InvoiceNumber, Amount, Discount, FixedDiscount) = (termId, studentId, sequence, invoiceNumber, amount, discount, fixedDiscount);
        items.AddRange(charged.Select(c => new FeeBillingItem(Id, c.Description, c.Charged)));
    }

    public Guid TermId { get; private set; }

    public Guid StudentId { get; private set; }

    public int Sequence { get; private set; } = 1;

    /// <summary>Empty when bursaries covered every line (nothing to invoice).</summary>
    public string InvoiceNumber { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    /// <summary>Bursaries taken off this invoice, of which <see cref="FixedDiscount"/> from fixed-amount bursaries.</summary>
    public decimal Discount { get; private set; }

    public decimal FixedDiscount { get; private set; }

    public IReadOnlyList<FeeBillingItem> Items => items;
}

public sealed class FeeBillingItem : Entity
{
    private FeeBillingItem() { } // EF Core

    internal FeeBillingItem(Guid billingId, string description, decimal charged) => (BillingId, Description, Charged) = (billingId, description, charged);

    public Guid BillingId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>After bursaries (0 when fully covered).</summary>
    public decimal Charged { get; private set; }
}
