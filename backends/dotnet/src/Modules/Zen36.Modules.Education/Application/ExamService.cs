using Microsoft.Extensions.Options;
using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

/// <summary>An exam or a combination, resolved to weighted exam parts.</summary>
public sealed record ResultSource(string Code, string Name, int Year, Guid? TermId, string ScaleCode, IReadOnlyList<ExamPart> Parts, bool Published, DateOnly Date);

/// <summary>Results of one grade for one source, with everything needed to label them.</summary>
public sealed record GradeResults(
    ResultSource Source, Grade Grade, GradingScale Scale, IReadOnlyDictionary<Guid, ClassStream> Streams, IReadOnlyDictionary<Guid, Subject> Subjects,
    IReadOnlyDictionary<Guid, Student> Students, IReadOnlyList<TeachingAssignment> Teachers, IReadOnlyList<StudentResult> Results)
{
    public TeachingAssignment? TeacherOf(Guid streamId, Guid? subjectId) => Teachers.FirstOrDefault(t => t.StreamId == streamId && t.SubjectId == subjectId);
}

/// <summary>Exams, marks entry, combinations (per term or per year) and ranked results with positions in stream and grade.</summary>
public sealed class ExamService(
    IEducationRepository store,
    IEducationUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IOptions<EducationOptions> options) : IExamService
{
    public const string ManageExams = "edu.exams.manage";

    public async Task<IReadOnlyList<ExamDto>> ListExamsAsync(int year, CancellationToken cancellationToken)
    {
        var terms = (await store.ListAsync<Term>(null, cancellationToken)).ToDictionary(t => t.Id, t => t.Code);
        return [.. (await store.ListAsync<Exam>(e => e.Year == year, cancellationToken)).OrderBy(e => e.SatOn).Select(e => ToDto(e, terms[e.TermId]))];
    }

    public async Task<Result<ExamDto>> CreateExamAsync(CreateExamRequest request, CancellationToken cancellationToken)
    {
        if (await One<Term>(t => t.Code == Norm(request.TermCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        if (await One<GradingScale>(s => s.Code == Norm(request.ScaleCode), cancellationToken) is null)
        {
            return EduErrors.NotFound("Grading scale", request.ScaleCode);
        }

        var created = Exam.Create(request.Code, request.Name, term, request.SatOn, request.OutOf, request.ScaleCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var exam = created.Value;
        if (await One<Exam>(e => e.Code == exam.Code, cancellationToken) is not null || await One<Combination>(c => c.Code == exam.Code, cancellationToken) is not null)
        {
            return EduErrors.Exists("Exam", exam.Code);
        }

        store.Add(exam);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? ToDto(exam, term.Code) : EduErrors.Exists("Exam", exam.Code);
    }

    /// <summary>
    /// Marks of one subject for one stream (raw scores out of the exam's OutOf). When the stream's subject teacher has a
    /// sign-in, only they or an exam manager may enter them.
    /// </summary>
    public async Task<Result<MarksSavedDto>> EnterMarksAsync(string examCode, EnterMarksRequest request, CancellationToken cancellationToken)
    {
        if (await One<Exam>(e => e.Code == Norm(examCode), cancellationToken) is not { } exam)
        {
            return EduErrors.NotFound("Exam", examCode);
        }

        if (exam.IsPublished)
        {
            return EduErrors.ExamNotOpen(exam.Code);
        }

        if (await One<Subject>(s => s.Code == Norm(request.SubjectCode), cancellationToken) is not { IsActive: true } subject)
        {
            return EduErrors.NotFound("Subject", request.SubjectCode);
        }

        if (await One<ClassStream>(s => s.Code == Norm(request.StreamCode), cancellationToken) is not { } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        var teacher = await One<TeachingAssignment>(a => a.Year == exam.Year && a.StreamId == stream.Id && a.SubjectId == subject.Id, cancellationToken);
        if (teacher?.UserName is { } owner && !string.Equals(owner, currentUser.UserName, StringComparison.OrdinalIgnoreCase) && !currentUser.HasPermission(ManageExams))
        {
            return EduErrors.NotYourClass(subject.Code, stream.Code);
        }

        var inputs = request.Marks ?? [];
        if (inputs.Count == 0 || inputs.Count > 500 || inputs.Any(m => m.Score is { } s && (s < 0 || s > exam.OutOf || decimal.Round(s, 2) != s))
            || inputs.Select(m => Norm(m.AdmissionNo)).Distinct().Count() != inputs.Count)
        {
            return EduErrors.Invalid($"1-500 marks, one per student, each 0 to {exam.OutOf} (2 decimals).");
        }

        var enrolled = (await store.ListAsync<Enrolment>(e => e.Year == exam.Year && e.StreamId == stream.Id, cancellationToken)).Select(e => e.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => enrolled.Contains(s.Id), cancellationToken)).ToDictionary(s => s.AdmissionNo);
        var unknown = inputs.Select(m => Norm(m.AdmissionNo)).Where(a => !students.ContainsKey(a)).ToList();
        if (unknown.Count > 0)
        {
            return EduErrors.Invalid($"Not in {stream.Code} in {exam.Year}: {string.Join(", ", unknown)}.");
        }

        var existing = (await store.ListAsync<Mark>(m => m.ExamId == exam.Id && m.SubjectId == subject.Id && enrolled.Contains(m.StudentId), cancellationToken)).ToDictionary(m => m.StudentId);
        int saved = 0, removed = 0;
        foreach (var input in inputs)
        {
            var student = students[Norm(input.AdmissionNo)];
            existing.TryGetValue(student.Id, out var mark);
            if (input.Score is not { } score)
            {
                if (mark is not null)
                {
                    store.Remove(mark);
                    removed++;
                }

                continue;
            }

            if (mark is null)
            {
                store.Add(new Mark(exam.Id, student.Id, subject.Id, score));
            }
            else
            {
                mark.Change(score);
            }

            saved++;
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? new MarksSavedDto(saved, removed) : EduErrors.Exists("Mark", "for this exam and subject (entered at the same time); reload and retry");
    }

    /// <summary>Locks the marks and releases the results (slips, merit lists, reports).</summary>
    public async Task<Result<ExamDto>> PublishAsync(string examCode, CancellationToken cancellationToken) =>
        await WithExamAsync(examCode, e => e.Publish(currentUser.UserName ?? "?", clock.UtcNow), cancellationToken);

    public async Task<Result<ExamDto>> ReopenAsync(string examCode, CancellationToken cancellationToken) =>
        await WithExamAsync(examCode, e =>
        {
            e.Reopen();
            return Result.Success();
        }, cancellationToken);

    public async Task<IReadOnlyList<CombinationDto>> ListCombinationsAsync(int year, CancellationToken cancellationToken)
    {
        var terms = (await store.ListAsync<Term>(null, cancellationToken)).ToDictionary(t => t.Id, t => t.Code);
        var exams = (await store.ListAsync<Exam>(e => e.Year == year, cancellationToken)).ToDictionary(e => e.Id, e => e.Code);
        return [.. (await store.ListAsync<Combination>(c => c.Year == year, cancellationToken)).OrderBy(c => c.Code).Select(c => ToDto(c, terms, exams))];
    }

    public async Task<Result<CombinationDto>> CreateCombinationAsync(CreateCombinationRequest request, CancellationToken cancellationToken)
    {
        Term? term = null;
        if (!string.IsNullOrWhiteSpace(request.TermCode) && (term = await One<Term>(t => t.Code == Norm(request.TermCode), cancellationToken)) is null)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        if (await One<GradingScale>(s => s.Code == Norm(request.ScaleCode), cancellationToken) is null)
        {
            return EduErrors.NotFound("Grading scale", request.ScaleCode);
        }

        var codes = (request.Parts ?? []).Select(p => Norm(p.ExamCode)).ToList();
        var exams = (await store.ListAsync<Exam>(e => codes.Contains(e.Code), cancellationToken)).ToDictionary(e => e.Code);
        if (codes.FirstOrDefault(c => !exams.ContainsKey(c)) is { } missing)
        {
            return EduErrors.NotFound("Exam", missing);
        }

        var created = Combination.Create(request.Code, request.Name, request.Year, term, request.ScaleCode, [.. (request.Parts ?? []).Select(p => (exams[Norm(p.ExamCode)], p.Weight))]);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var combo = created.Value;
        if (await One<Combination>(c => c.Code == combo.Code, cancellationToken) is not null || await One<Exam>(e => e.Code == combo.Code, cancellationToken) is not null)
        {
            return EduErrors.Exists("Combination", combo.Code);
        }

        store.Add(combo);
        var terms = (await store.ListAsync<Term>(null, cancellationToken)).ToDictionary(t => t.Id, t => t.Code);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? ToDto(combo, terms, exams.Values.ToDictionary(e => e.Id, e => e.Code))
            : EduErrors.Exists("Combination", combo.Code);
    }

    public async Task<Result<IReadOnlyList<ResultRowDto>>> ResultsAsync(string source, string gradeCode, string? streamCode, CancellationToken cancellationToken)
    {
        if (await One<Grade>(g => g.Code == Norm(gradeCode), cancellationToken) is not { } grade)
        {
            return EduErrors.NotFound("Grade", gradeCode);
        }

        var computed = await ComputeAsync(source, grade, cancellationToken);
        if (computed.IsFailure)
        {
            return computed.Error;
        }

        var r = computed.Value;
        var stream = streamCode is null ? null : Norm(streamCode);
        return Result<IReadOnlyList<ResultRowDto>>.Success([.. r.Results
            .Where(x => (stream is null || r.Streams[x.StreamId].Code == stream) && currentUser.CanSeeOrgUnit(r.Streams[x.StreamId].Campus))
            .Select(x => new ResultRowDto(x.GradePosition, x.GradeCount, x.StreamPosition, x.StreamCount, r.Students[x.StudentId].AdmissionNo, r.Students[x.StudentId].FullName,
                r.Streams[x.StreamId].Code, x.Subjects.Count, x.Total, x.Mean, x.MeanGrade, x.MeanPoints))]);
    }

    public async Task<Result<ResultSlipDto>> SlipAsync(string source, string admissionNo, CancellationToken cancellationToken)
    {
        var resolved = await SourceAsync(source, cancellationToken);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        if (await One<Student>(s => s.AdmissionNo == Norm(admissionNo), cancellationToken) is not { } student)
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var year = resolved.Value.Year;
        if (await One<Enrolment>(e => e.StudentId == student.Id && e.Year == year, cancellationToken) is not { } enrolment
            || await One<ClassStream>(s => s.Id == enrolment.StreamId, cancellationToken) is not { } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Result", $"{student.AdmissionNo} {resolved.Value.Code}");
        }

        var grade = (await One<Grade>(g => g.Id == stream.GradeId, cancellationToken))!;
        var computed = await ComputeAsync(source, grade, cancellationToken);
        if (computed.IsFailure)
        {
            return computed.Error;
        }

        var r = computed.Value;
        if (r.Results.FirstOrDefault(x => x.StudentId == student.Id) is not { } mine)
        {
            return EduErrors.NotFound("Result", $"{student.AdmissionNo} {r.Source.Code}");
        }

        var terms = await store.ListAsync<Term>(null, cancellationToken);
        return new ResultSlipDto(
            r.Source.Code, r.Source.Name, r.Source.Year, terms.FirstOrDefault(t => t.Id == r.Source.TermId)?.Code, student.AdmissionNo, student.FullName, grade.Name,
            stream.Name, r.TeacherOf(stream.Id, null)?.TeacherName,
            [.. mine.Subjects.Select(s => new SlipSubjectDto(r.Subjects[s.SubjectId].Code, r.Subjects[s.SubjectId].Name, s.Score, s.Grade, s.Points, s.Remark,
                s.StreamPosition, s.GradePosition, r.TeacherOf(stream.Id, s.SubjectId)?.TeacherName)).OrderBy(s => s.SubjectCode)],
            mine.Total, mine.Mean, mine.MeanGrade, mine.MeanPoints, mine.Remark, mine.StreamPosition, mine.StreamCount, mine.GradePosition, mine.GradeCount);
    }

    /// <summary>An exam code or a combination code. Unpublished results are visible only to exam managers (preview).</summary>
    public async Task<Result<ResultSource>> SourceAsync(string code, CancellationToken cancellationToken)
    {
        var c = Norm(code);
        ResultSource? source = null;
        if (await One<Exam>(e => e.Code == c, cancellationToken) is { } exam)
        {
            source = new(exam.Code, exam.Name, exam.Year, exam.TermId, exam.ScaleCode, [new(exam.Id, 100, exam.OutOf)], exam.IsPublished, exam.SatOn);
        }
        else if (await One<Combination>(x => x.Code == c, cancellationToken) is { } combo)
        {
            var ids = combo.Parts.Select(p => p.ExamId).ToList();
            var exams = (await store.ListAsync<Exam>(e => ids.Contains(e.Id), cancellationToken)).ToDictionary(e => e.Id);
            source = new(combo.Code, combo.Name, combo.Year, combo.TermId, combo.ScaleCode, [.. combo.Parts.Select(p => new ExamPart(p.ExamId, p.Weight, exams[p.ExamId].OutOf))],
                exams.Values.All(e => e.IsPublished), exams.Values.Max(e => e.SatOn));
        }

        if (source is null)
        {
            return EduErrors.NotFound("Exam or combination", code);
        }

        return source.Published || currentUser.HasPermission(ManageExams) ? source : EduErrors.NotPublished(source.Code);
    }

    /// <summary>Ranks every student of the grade for the source (positions count the whole grade, whoever is looking).</summary>
    public async Task<Result<GradeResults>> ComputeAsync(string sourceCode, Grade grade, CancellationToken cancellationToken)
    {
        var resolved = await SourceAsync(sourceCode, cancellationToken);
        if (resolved.IsFailure)
        {
            return resolved.Error;
        }

        var source = resolved.Value;
        if (await One<GradingScale>(s => s.Code == source.ScaleCode, cancellationToken) is not { } scale)
        {
            return EduErrors.NotFound("Grading scale", source.ScaleCode);
        }

        var streams = (await store.ListAsync<ClassStream>(s => s.GradeId == grade.Id, cancellationToken)).ToDictionary(s => s.Id);
        var streamIds = streams.Keys.ToList();
        var streamOf = (await store.ListAsync<Enrolment>(e => e.Year == source.Year && streamIds.Contains(e.StreamId), cancellationToken)).ToDictionary(e => e.StudentId, e => e.StreamId);
        var studentIds = streamOf.Keys.ToList();
        var examIds = source.Parts.Select(p => p.ExamId).ToList();
        var marks = await store.ListAsync<Mark>(m => examIds.Contains(m.ExamId) && studentIds.Contains(m.StudentId), cancellationToken);
        var results = ResultsEngine.Rank(ResultsEngine.Combine(source.Parts, marks), streamOf, scale, options.Value.RankBy);
        var shown = results.Select(r => r.StudentId).ToList();
        return new GradeResults(
            source, grade, scale, streams,
            (await store.ListAsync<Subject>(null, cancellationToken)).ToDictionary(s => s.Id),
            (await store.ListAsync<Student>(s => shown.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id),
            await store.ListAsync<TeachingAssignment>(a => a.Year == source.Year && streamIds.Contains(a.StreamId), cancellationToken),
            results);
    }

    private async Task<T?> One<T>(System.Linq.Expressions.Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity => (await store.ListAsync(where, ct)).FirstOrDefault();

    private async Task<Result<ExamDto>> WithExamAsync(string examCode, Func<Exam, Result> change, CancellationToken ct)
    {
        if (await One<Exam>(e => e.Code == Norm(examCode), ct) is not { } exam)
        {
            return EduErrors.NotFound("Exam", examCode);
        }

        var changed = change(exam);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ToDto(exam, (await One<Term>(t => t.Id == exam.TermId, ct))!.Code);
    }

    private static string Norm(string? code) => SchoolService.Norm(code);

    private static ExamDto ToDto(Exam e, string termCode) =>
        new(e.Id, e.Code, e.Name, termCode, e.Year, e.SatOn, e.OutOf, e.ScaleCode, e.IsPublished, e.PublishedBy);

    private static CombinationDto ToDto(Combination c, IReadOnlyDictionary<Guid, string> terms, IReadOnlyDictionary<Guid, string> exams) =>
        new(c.Code, c.Name, c.Year, c.TermId is { } t ? terms[t] : null, c.ScaleCode, [.. c.Parts.Select(p => new CombinationPartInput(exams[p.ExamId], p.Weight))]);
}
