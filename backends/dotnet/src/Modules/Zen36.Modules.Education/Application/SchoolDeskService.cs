using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Zen36.Modules.Education.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

public sealed record SchoolChoiceDto(string Code, string Name);

public sealed record SchoolAccountDto(string Code, string Name, string Type);

/// <summary>What the forms offer. FeesReady false: the currency or receivable account is not set, so fees cannot be billed.</summary>
public sealed record SchoolChoicesDto(
    bool FeesReady, string? CurrencyCode, IReadOnlyList<SchoolChoiceDto> Users, IReadOnlyList<SchoolChoiceDto> Campuses, IReadOnlyList<SchoolAccountDto> IncomeAccounts);

public sealed record ChangeTermRequest(string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record ChangeGradeRequest(string Name, int Level, bool IsActive);

public sealed record ChangeStreamRequest(string Name, string? Campus, bool IsActive);

public sealed record ChangeSubjectRequest(string Name, string? Department, bool IsActive);

public sealed record ChangeExamRequest(string Name, DateOnly SatOn, string ScaleCode);

/// <summary>A fee invoice raised for a student in a term. No number when bursaries covered it all.</summary>
public sealed record BilledStudentDto(string AdmissionNo, string Name, string? StreamCode, string? InvoiceNumber, DateTimeOffset BilledAt, decimal Amount, decimal Discount);

/// <summary>The marks of one subject in one stream. CanEnter: the signed-in user may enter them (while the exam is not published).</summary>
public sealed record ExamSheetDto(string StreamCode, string GradeCode, string SubjectCode, string? TeacherName, int Entered, int Students, bool CanEnter);

public sealed record ExamDetailDto(ExamDto Exam, IReadOnlyList<ExamSheetDto> Sheets);

public sealed record MarkLineDto(string AdmissionNo, string Name, decimal? Score);

public sealed record MarkSheetDto(string ExamCode, string StreamCode, string SubjectCode, decimal OutOf, bool Published, IReadOnlyList<MarkLineDto> Students);

public sealed record DutyRosterSummaryDto(string Code, string Name, string TermCode, DateOnly StartDate, DateOnly EndDate, int TeachersPerSlot, DutySlotLength SlotLength);

public sealed record TimetableSummaryDto(string Code, string Name, string TermCode, bool Published, int Lessons, int Required);

/// <summary>What the school screens need besides the daily work: lists to choose from, corrections to set-up, and removing what was never used.</summary>
public sealed class SchoolDeskService(
    IEducationRepository store,
    IEducationUnitOfWork unitOfWork,
    IUserDirectory users,
    IOrganisation organisation,
    IAccountList accounts,
    ICurrentUser currentUser,
    IClock clock,
    IOptions<EducationOptions> options)
{
    public async Task<SchoolChoicesDto> ChoicesAsync(CancellationToken ct)
    {
        var o = options.Value;
        var setsUp = currentUser.HasPermission("edu.setup.manage");
        var campuses = setsUp || currentUser.HasPermission("edu.boarding.manage");
        return new(
            !string.IsNullOrWhiteSpace(o.CurrencyCode) && !string.IsNullOrWhiteSpace(o.ReceivableAccountCode),
            string.IsNullOrWhiteSpace(o.CurrencyCode) ? null : o.CurrencyCode,
            setsUp ? [.. (await users.ListActiveAsync(ct)).Select(u => new SchoolChoiceDto(u.UserName, u.DisplayName))] : [],
            campuses ? [.. (await organisation.ListAsync(ct)).Where(u => u is { IsActive: true, Kind: "Branch" or "Company" } && currentUser.CanSeeOrgUnit(u.Code)).OrderBy(u => u.Name).Select(u => new SchoolChoiceDto(u.Code, u.Name))] : [],
            currentUser.HasPermission("edu.fees.manage")
                ? [.. (await accounts.ListActiveAsync(ct)).Where(a => a.Type == "Income").Select(a => new SchoolAccountDto(a.Code, a.Name, a.Type))] : []);
    }

    /// <summary>Name and dates; the exams of the term must stay inside them.</summary>
    public async Task<Result<TermDto>> ChangeTermAsync(string code, ChangeTermRequest r, CancellationToken ct)
    {
        if (await One<Term>(t => t.Code == Norm(code), ct) is not { } term)
        {
            return EduErrors.NotFound("Term", code);
        }

        if ((await store.ListAsync<Exam>(e => e.TermId == term.Id && (e.SatOn < r.StartDate || e.SatOn > r.EndDate), ct)).FirstOrDefault() is { } outside)
        {
            return EduErrors.Invalid($"Exam {outside.Code} was sat on {outside.SatOn:yyyy-MM-dd}, outside these dates.");
        }

        return await SavedAsync(term.Change(r.Name, r.StartDate, r.EndDate),
            () => new TermDto(term.Id, term.Code, term.Year, term.Number, term.Name, term.StartDate, term.EndDate), ct);
    }

    public async Task<Result<GradeDto>> ChangeGradeAsync(string code, ChangeGradeRequest r, CancellationToken ct)
    {
        if (await One<Grade>(g => g.Code == Norm(code), ct) is not { } grade)
        {
            return EduErrors.NotFound("Grade", code);
        }

        var streams = await store.ListAsync<ClassStream>(s => s.GradeId == grade.Id, ct);
        return await SavedAsync(grade.Change(r.Name, r.Level, r.IsActive), () => new GradeDto(grade.Id, grade.Code, grade.Name, grade.Level, grade.IsActive,
            [.. streams.OrderBy(s => s.Name).Select(s => ToDto(s, grade.Code))]), ct);
    }

    public async Task<Result<StreamDto>> ChangeStreamAsync(string code, ChangeStreamRequest r, CancellationToken ct)
    {
        if (await One<ClassStream>(s => s.Code == Norm(code), ct) is not { } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Stream", code);
        }

        var name = r.Name?.Trim();
        if (await One<ClassStream>(s => s.GradeId == stream.GradeId && s.Name == name && s.Id != stream.Id, ct) is not null)
        {
            return EduErrors.Exists("Stream", name!);
        }

        var grade = (await One<Grade>(g => g.Id == stream.GradeId, ct))!;
        return await SavedAsync(stream.Change(name, r.Campus, r.IsActive), () => ToDto(stream, grade.Code), ct);
    }

    public async Task<Result<SubjectDto>> ChangeSubjectAsync(string code, ChangeSubjectRequest r, CancellationToken ct) =>
        await One<Subject>(s => s.Code == Norm(code), ct) is { } s
            ? await SavedAsync(s.Change(r.Name, r.Department, r.IsActive), () => new SubjectDto(s.Id, s.Code, s.Name, s.IsActive, s.Department), ct)
            : EduErrors.NotFound("Subject", code);

    public async Task<Result<IReadOnlyList<FeeStructureDto>>> FeeStructuresAsync(string termCode, CancellationToken ct)
    {
        if (await One<Term>(t => t.Code == Norm(termCode), ct) is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var grades = (await store.ListAsync<Grade>(null, ct)).ToDictionary(g => g.Id);
        return Result<IReadOnlyList<FeeStructureDto>>.Success([.. (await store.ListAsync<FeeStructure>(f => f.TermId == term.Id, ct)).OrderBy(f => grades[f.GradeId].Level)
            .Select(f => new FeeStructureDto(term.Code, grades[f.GradeId].Code, f.Billed, f.Total,
                [.. f.Lines.Select(l => new FeeLineInput(l.Description, l.IncomeAccountCode, l.Amount, l.BoardersOnly, l.Optional))]))]);
    }

    public async Task<Result<IReadOnlyList<BilledStudentDto>>> BilledAsync(string termCode, CancellationToken ct)
    {
        if (await One<Term>(t => t.Code == Norm(termCode), ct) is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var billings = await store.ListAsync<FeeBilling>(b => b.TermId == term.Id, ct);
        var ids = billings.Select(b => b.StudentId).ToHashSet();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), ct)).ToDictionary(s => s.Id);
        var streams = (await store.ListAsync<ClassStream>(null, ct)).ToDictionary(s => s.Id);
        var streamOf = (await store.ListAsync<Enrolment>(e => e.Year == term.Year && ids.Contains(e.StudentId), ct)).ToDictionary(e => e.StudentId, e => streams[e.StreamId]);
        return Result<IReadOnlyList<BilledStudentDto>>.Success([.. billings.Where(b => currentUser.CanSeeOrgUnit(streamOf.GetValueOrDefault(b.StudentId)?.Campus))
            .OrderBy(b => students[b.StudentId].AdmissionNo).ThenBy(b => b.Sequence)
            .Select(b => new BilledStudentDto(students[b.StudentId].AdmissionNo, students[b.StudentId].FullName, streamOf.GetValueOrDefault(b.StudentId)?.Code,
                b.InvoiceNumber.Length == 0 ? null : b.InvoiceNumber, b.CreatedAt, b.Amount, b.Discount))]);
    }

    /// <summary>The exam and its mark sheets: each subject taught in each stream that year, and any other with marks.</summary>
    public async Task<Result<ExamDetailDto>> ExamAsync(string code, CancellationToken ct)
    {
        if (await One<Exam>(e => e.Code == Norm(code), ct) is not { } exam)
        {
            return EduErrors.NotFound("Exam", code);
        }

        var streams = (await store.ListAsync<ClassStream>(null, ct)).Where(s => currentUser.CanSeeOrgUnit(s.Campus)).ToDictionary(s => s.Id);
        var grades = (await store.ListAsync<Grade>(null, ct)).ToDictionary(g => g.Id);
        var subjects = (await store.ListAsync<Subject>(null, ct)).ToDictionary(s => s.Id);
        var streamOf = (await store.ListAsync<Enrolment>(e => e.Year == exam.Year, ct)).Where(e => streams.ContainsKey(e.StreamId)).ToDictionary(e => e.StudentId, e => e.StreamId);
        var active = (await store.ListAsync<Student>(s => s.Status == StudentStatus.Active, ct)).Select(s => s.Id).ToHashSet();
        var teachers = await store.ListAsync<TeachingAssignment>(a => a.Year == exam.Year && a.SubjectId != null, ct);
        var entered = (await store.ListAsync<Mark>(m => m.ExamId == exam.Id, ct)).Where(m => streamOf.ContainsKey(m.StudentId))
            .GroupBy(m => (Stream: streamOf[m.StudentId], Subject: m.SubjectId)).ToDictionary(g => g.Key, g => g.Count());
        var keys = teachers.Where(a => streams.TryGetValue(a.StreamId, out var s) && s.IsActive).Select(a => (Stream: a.StreamId, Subject: a.SubjectId!.Value)).Union(entered.Keys);
        var sheets = keys.Select(k =>
        {
            var teacher = teachers.FirstOrDefault(a => a.StreamId == k.Stream && a.SubjectId == k.Subject);
            return new ExamSheetDto(streams[k.Stream].Code, grades[streams[k.Stream].GradeId].Code, subjects[k.Subject].Code, teacher?.TeacherName,
                entered.GetValueOrDefault(k), streamOf.Count(e => e.Value == k.Stream && active.Contains(e.Key)), CanEnter(teacher));
        }).OrderBy(s => s.StreamCode).ThenBy(s => s.SubjectCode).ToList();
        return new ExamDetailDto(await ToDtoAsync(exam, ct), sheets);
    }

    /// <summary>Name, day and grading scale of an exam not published yet; what it is out of is fixed.</summary>
    public async Task<Result<ExamDto>> ChangeExamAsync(string code, ChangeExamRequest r, CancellationToken ct)
    {
        if (await One<Exam>(e => e.Code == Norm(code), ct) is not { } exam)
        {
            return EduErrors.NotFound("Exam", code);
        }

        if (await One<GradingScale>(s => s.Code == Norm(r.ScaleCode), ct) is null)
        {
            return EduErrors.NotFound("Grading scale", r.ScaleCode);
        }

        var changed = exam.Change(r.Name, (await One<Term>(t => t.Id == exam.TermId, ct))!, r.SatOn, r.ScaleCode);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await ToDtoAsync(exam, ct);
    }

    /// <summary>The students of a stream with their marks in one subject: for those who may enter them.</summary>
    public async Task<Result<MarkSheetDto>> MarkSheetAsync(string code, string streamCode, string subjectCode, CancellationToken ct)
    {
        if (await One<Exam>(e => e.Code == Norm(code), ct) is not { } exam)
        {
            return EduErrors.NotFound("Exam", code);
        }

        if (await One<ClassStream>(s => s.Code == Norm(streamCode), ct) is not { } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Stream", streamCode);
        }

        if (await One<Subject>(s => s.Code == Norm(subjectCode), ct) is not { } subject)
        {
            return EduErrors.NotFound("Subject", subjectCode);
        }

        if (!CanEnter(await One<TeachingAssignment>(a => a.Year == exam.Year && a.StreamId == stream.Id && a.SubjectId == subject.Id, ct)))
        {
            return EduErrors.NotYourClass(subject.Code, stream.Code);
        }

        var ids = (await store.ListAsync<Enrolment>(e => e.Year == exam.Year && e.StreamId == stream.Id, ct)).Select(e => e.StudentId).ToList();
        var marks = (await store.ListAsync<Mark>(m => m.ExamId == exam.Id && m.SubjectId == subject.Id && ids.Contains(m.StudentId), ct)).ToDictionary(m => m.StudentId, m => m.Score);
        var students = await store.ListAsync<Student>(s => ids.Contains(s.Id), ct);
        return new MarkSheetDto(exam.Code, stream.Code, subject.Code, exam.OutOf, exam.IsPublished,
            [.. students.Where(s => s.Status == StudentStatus.Active || marks.ContainsKey(s.Id)).OrderBy(s => s.AdmissionNo)
                .Select(s => new MarkLineDto(s.AdmissionNo, s.FullName, marks.TryGetValue(s.Id, out var score) ? score : null))]);
    }

    /// <summary>An exam made by mistake: without marks and in no combination.</summary>
    public async Task<Result> RemoveExamAsync(string code, CancellationToken ct)
    {
        if (await One<Exam>(e => e.Code == Norm(code), ct) is not { } exam)
        {
            return EduErrors.NotFound("Exam", code);
        }

        if (exam.IsPublished || await One<Mark>(m => m.ExamId == exam.Id, ct) is not null)
        {
            return EduErrors.InUse($"Exam {exam.Code} has marks");
        }

        if (await One<CombinationPart>(p => p.ExamId == exam.Id, ct) is not null)
        {
            return EduErrors.InUse($"Exam {exam.Code} is part of a combination");
        }

        store.Remove(exam);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Only the way results are put together; the exams and their marks stay.</summary>
    public async Task<Result> RemoveCombinationAsync(string code, CancellationToken ct)
    {
        if (await One<Combination>(c => c.Code == Norm(code), ct) is not { } combination)
        {
            return EduErrors.NotFound("Combination", code);
        }

        foreach (var part in combination.Parts.ToList())
        {
            store.Remove(part);
        }

        store.Remove(combination);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<DutyRosterSummaryDto>> RostersAsync(CancellationToken ct)
    {
        var terms = (await store.ListAsync<Term>(null, ct)).ToDictionary(t => t.Id, t => t.Code);
        return [.. (await store.ListAsync<DutyRoster>(null, ct)).OrderByDescending(r => r.StartDate).ThenBy(r => r.Code)
            .Select(r => new DutyRosterSummaryDto(r.Code, r.Name, terms[r.TermId], r.StartDate, r.EndDate, r.TeachersPerSlot, r.SlotLength))];
    }

    /// <summary>A roster that has not started. One that has is a record of who was on duty.</summary>
    public async Task<Result> RemoveRosterAsync(string code, CancellationToken ct)
    {
        if (await One<DutyRoster>(r => r.Code == Norm(code), ct) is not { } roster)
        {
            return EduErrors.NotFound("Roster", code);
        }

        if (roster.StartDate <= clock.Today)
        {
            return EduErrors.InUse($"Roster {roster.Code} has started");
        }

        await RemoveAllAsync<DutyAssignment>(a => a.RosterId == roster.Id, ct);
        store.Remove(roster);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Drafts are listed only for those who make timetables.</summary>
    public async Task<IReadOnlyList<TimetableSummaryDto>> TimetablesAsync(CancellationToken ct)
    {
        var drafts = currentUser.HasPermission(TimetableService.ManageTimetables);
        var all = (await store.ListAsync<Timetable>(null, ct)).Where(t => drafts || t.PublishedAt is not null).ToList();
        var ids = all.Select(t => t.Id).ToList();
        var terms = (await store.ListAsync<Term>(null, ct)).ToDictionary(t => t.Id);
        var lessons = (await store.ListAsync<TimetableLesson>(l => ids.Contains(l.TimetableId), ct)).CountBy(l => l.TimetableId).ToDictionary();
        var required = (await store.ListAsync<TimetableRequirement>(r => ids.Contains(r.TimetableId), ct)).GroupBy(r => r.TimetableId).ToDictionary(g => g.Key, g => g.Sum(r => r.LessonsPerWeek));
        return [.. all.OrderByDescending(t => terms[t.TermId].StartDate).ThenBy(t => t.Code)
            .Select(t => new TimetableSummaryDto(t.Code, t.Name, terms[t.TermId].Code, t.PublishedAt is not null, lessons.GetValueOrDefault(t.Id), required.GetValueOrDefault(t.Id)))];
    }

    public async Task<Result> RemoveTimetableAsync(string code, CancellationToken ct)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), ct) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        if (tt.PublishedAt is not null)
        {
            return EduErrors.InUse($"Timetable {tt.Code} is published");
        }

        await RemoveAllAsync<LessonCover>(x => x.TimetableId == tt.Id, ct);
        await RemoveAllAsync<TimetableLesson>(x => x.TimetableId == tt.Id, ct);
        await RemoveAllAsync<TimetableRequirement>(x => x.TimetableId == tt.Id, ct);
        await RemoveAllAsync<TeacherUnavailability>(x => x.TimetableId == tt.Id, ct);
        store.Remove(tt);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>The same rule as entering marks: the subject's teacher when they have a sign-in, or an exam manager.</summary>
    private bool CanEnter(TeachingAssignment? teacher) =>
        currentUser.HasPermission(ExamService.ManageExams)
        || (currentUser.HasPermission("edu.marks.enter") && (teacher?.UserName is not { } owner || string.Equals(owner, currentUser.UserName, StringComparison.OrdinalIgnoreCase)));

    private async Task RemoveAllAsync<T>(Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity
    {
        foreach (var row in await store.ListAsync(where, ct))
        {
            store.Remove(row);
        }
    }

    private async Task<Result<T>> SavedAsync<T>(Result changed, Func<T> dto, CancellationToken ct)
    {
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return dto();
    }

    private async Task<ExamDto> ToDtoAsync(Exam e, CancellationToken ct) =>
        new(e.Id, e.Code, e.Name, (await One<Term>(t => t.Id == e.TermId, ct))!.Code, e.Year, e.SatOn, e.OutOf, e.ScaleCode, e.IsPublished, e.PublishedBy);

    private static StreamDto ToDto(ClassStream s, string gradeCode) => new(s.Id, s.Code, gradeCode, s.Name, s.Campus, s.IsActive);

    private async Task<T?> One<T>(Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity => (await store.ListAsync(where, ct)).FirstOrDefault();

    private static string Norm(string? code) => SchoolService.Norm(code);
}
