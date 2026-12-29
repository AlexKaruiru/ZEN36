using Microsoft.Extensions.Options;
using Zen36.Modules.Education.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

/// <summary>School setup (terms, grades, streams, subjects, teachers, grading), students and per-student fee billing.</summary>
public sealed class SchoolService(
    IEducationRepository store,
    IEducationUnitOfWork unitOfWork,
    IReceivablesService receivables,
    ICustomerDirectory customers,
    ICurrentUser currentUser,
    IClock clock,
    IOptions<EducationOptions> options) : ISchoolService
{
    public async Task<IReadOnlyList<TermDto>> ListTermsAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<Term>(null, cancellationToken)).OrderBy(t => t.StartDate).Select(ToDto)];

    public async Task<Result<TermDto>> CreateTermAsync(CreateTermRequest request, CancellationToken cancellationToken)
    {
        var created = Term.Create(request.Code, request.Year, request.Number, request.Name, request.StartDate, request.EndDate);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var t = created.Value;
        if ((await store.ListAsync<Term>(x => x.Code == t.Code || (x.Year == t.Year && x.Number == t.Number), cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Term", t.Code);
        }

        return await AddAsync(t, t.Code, ToDto(t), cancellationToken);
    }

    public async Task<IReadOnlyList<GradeDto>> ListGradesAsync(CancellationToken cancellationToken)
    {
        var grades = await store.ListAsync<Grade>(null, cancellationToken);
        var streams = await store.ListAsync<ClassStream>(null, cancellationToken);
        return [.. grades.OrderBy(g => g.Level).Select(g => ToDto(g, streams))];
    }

    public async Task<Result<GradeDto>> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken)
    {
        var created = Grade.Create(request.Code, request.Name, request.Level);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var g = created.Value;
        if ((await store.ListAsync<Grade>(x => x.Code == g.Code, cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Grade", g.Code);
        }

        return await AddAsync(g, g.Code, ToDto(g, []), cancellationToken);
    }

    public async Task<Result<StreamDto>> CreateStreamAsync(CreateStreamRequest request, CancellationToken cancellationToken)
    {
        if (await GradeAsync(request.GradeCode, cancellationToken) is not { } grade)
        {
            return EduErrors.NotFound("Grade", request.GradeCode);
        }

        var created = ClassStream.Create(request.Code, grade.Id, request.Name, request.Campus);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var s = created.Value;
        if ((await store.ListAsync<ClassStream>(x => x.Code == s.Code || (x.GradeId == grade.Id && x.Name == s.Name), cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Stream", s.Code);
        }

        return await AddAsync(s, s.Code, ToDto(s, grade.Code), cancellationToken);
    }

    public async Task<IReadOnlyList<SubjectDto>> ListSubjectsAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<Subject>(null, cancellationToken)).OrderBy(s => s.Code).Select(s => new SubjectDto(s.Id, s.Code, s.Name, s.IsActive, s.Department))];

    public async Task<Result<SubjectDto>> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken)
    {
        var created = Subject.Create(request.Code, request.Name, request.Department);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var s = created.Value;
        if ((await store.ListAsync<Subject>(x => x.Code == s.Code, cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Subject", s.Code);
        }

        return await AddAsync(s, s.Code, new SubjectDto(s.Id, s.Code, s.Name, s.IsActive, s.Department), cancellationToken);
    }

    public async Task<IReadOnlyList<AssignmentDto>> ListAssignmentsAsync(int year, CancellationToken cancellationToken)
    {
        var streams = (await store.ListAsync<ClassStream>(null, cancellationToken)).ToDictionary(s => s.Id, s => s.Code);
        var subjects = (await store.ListAsync<Subject>(null, cancellationToken)).ToDictionary(s => s.Id, s => s.Code);
        return [.. (await store.ListAsync<TeachingAssignment>(a => a.Year == year, cancellationToken))
            .Select(a => new AssignmentDto(a.Year, streams[a.StreamId], a.SubjectId is { } id ? subjects[id] : null, a.StaffNo, a.TeacherName, a.UserName))
            .OrderBy(a => a.StreamCode).ThenBy(a => a.SubjectCode)];
    }

    /// <summary>Sets (or replaces) the teacher of a subject in a stream for a year; no subject = class teacher.</summary>
    public async Task<Result<AssignmentDto>> AssignTeacherAsync(AssignTeacherRequest request, CancellationToken cancellationToken)
    {
        if (await StreamAsync(request.StreamCode, cancellationToken) is not { } stream)
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        Subject? subject = null;
        if (!string.IsNullOrWhiteSpace(request.SubjectCode) && (subject = await SubjectAsync(request.SubjectCode, cancellationToken)) is null)
        {
            return EduErrors.NotFound("Subject", request.SubjectCode);
        }

        if (request.Year is < 2000 or > 2200)
        {
            return EduErrors.Invalid("Year 2000-2200.");
        }

        var subjectId = subject?.Id;
        var existing = (await store.ListAsync<TeachingAssignment>(a => a.Year == request.Year && a.StreamId == stream.Id && a.SubjectId == subjectId, cancellationToken)).FirstOrDefault();
        Result set;
        if (existing is null)
        {
            var created = TeachingAssignment.Create(request.Year, stream.Id, subjectId, request.StaffNo, request.TeacherName, request.UserName);
            set = created.IsSuccess ? Result.Success() : Result.Failure(created.Error);
            if (created.IsSuccess)
            {
                store.Add(existing = created.Value);
            }
        }
        else
        {
            set = existing.Assign(request.StaffNo, request.TeacherName, request.UserName);
        }

        if (set.IsFailure)
        {
            return set.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return EduErrors.Exists("Assignment", $"{request.Year} {stream.Code} {subject?.Code ?? "class teacher"}");
        }

        return new AssignmentDto(existing!.Year, stream.Code, subject?.Code, existing.StaffNo, existing.TeacherName, existing.UserName);
    }

    public async Task<IReadOnlyList<ScaleDto>> ListScalesAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<GradingScale>(null, cancellationToken)).OrderBy(s => s.Code).Select(ToDto)];

    public async Task<Result<ScaleDto>> CreateScaleAsync(CreateScaleRequest request, CancellationToken cancellationToken)
    {
        var created = GradingScale.Create(request.Code, request.Name, [.. (request.Bands ?? []).Select(b => (b.Min, b.Grade, b.Points, b.Remark))]);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var s = created.Value;
        if ((await store.ListAsync<GradingScale>(x => x.Code == s.Code, cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Grading scale", s.Code);
        }

        return await AddAsync(s, s.Code, ToDto(s), cancellationToken);
    }

    public async Task<IReadOnlyList<StudentDto>> ListStudentsAsync(int year, string? streamCode, CancellationToken cancellationToken)
    {
        var streams = await VisibleStreamsAsync(cancellationToken);
        var grades = (await store.ListAsync<Grade>(null, cancellationToken)).ToDictionary(g => g.Id, g => g.Code);
        var code = streamCode?.Trim().ToUpperInvariant();
        var enrolments = (await store.ListAsync<Enrolment>(e => e.Year == year, cancellationToken))
            .Where(e => streams.TryGetValue(e.StreamId, out var s) && (code is null || s.Code == code)).ToDictionary(e => e.StudentId);
        var ids = enrolments.Keys.ToList();
        var students = await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken);
        return [.. students.OrderBy(s => s.AdmissionNo).Select(s => ToDto(s, enrolments[s.Id], streams, grades))];
    }

    public async Task<Result<StudentDto>> GetStudentAsync(string admissionNo, CancellationToken cancellationToken) =>
        await StudentAsync(admissionNo, cancellationToken) is { } s ? await DtoAsync(s, cancellationToken) : EduErrors.NotFound("Student", admissionNo);

    public Task<Result<ImportResult>> ImportStudentsAsync(ImportRequest<AdmitStudentRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, AdmitAsync, cancellationToken);

    /// <summary>Admits a student into a stream for a year. Their AR account (prefix + admission no) is opened at the first fee billing.</summary>
    public async Task<Result<StudentDto>> AdmitAsync(AdmitStudentRequest request, CancellationToken cancellationToken)
    {
        if (await StreamAsync(request.StreamCode, cancellationToken) is not { IsActive: true } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        var created = Student.Admit(request.AdmissionNo, options.Value.CustomerPrefix, request.AdmittedOn, Details(request.FirstName, request.LastName, request.OtherNames,
            request.Gender, request.DateOfBirth, request.GuardianName, request.GuardianPhone, request.GuardianEmail));
        if (created.IsFailure)
        {
            return created.Error;
        }

        var student = created.Value;
        if (request.Year < request.AdmittedOn.Year - 1 || request.Year > request.AdmittedOn.Year + 1)
        {
            return EduErrors.Invalid("The enrolment year must be the admission year (or next to it).");
        }

        if ((await store.ListAsync<Student>(x => x.AdmissionNo == student.AdmissionNo, cancellationToken)).Count > 0)
        {
            return EduErrors.Exists("Student", student.AdmissionNo);
        }

        store.Add(student);
        store.Add(new Enrolment(student.Id, request.Year, stream.Id));
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? await DtoAsync(student, cancellationToken) : EduErrors.Exists("Student", student.AdmissionNo);
    }

    public async Task<Result<StudentDto>> UpdateStudentAsync(string admissionNo, UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        if (await StudentAsync(admissionNo, cancellationToken) is not { } student)
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var set = student.Update(Details(request.FirstName, request.LastName, request.OtherNames, request.Gender, request.DateOfBirth,
            request.GuardianName, request.GuardianPhone, request.GuardianEmail));
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(student, cancellationToken);
    }

    /// <summary>Puts the student in a stream for a year (a stream change, or a late enrolment).</summary>
    public async Task<Result<StudentDto>> MoveStudentAsync(string admissionNo, MoveStudentRequest request, CancellationToken cancellationToken)
    {
        if (await StudentAsync(admissionNo, cancellationToken) is not { } student)
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        if (student.Status != StudentStatus.Active)
        {
            return EduErrors.StudentInactive(student.AdmissionNo);
        }

        if (await StreamAsync(request.StreamCode, cancellationToken) is not { IsActive: true } stream || !currentUser.CanSeeOrgUnit(stream.Campus))
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        if ((await store.ListAsync<Enrolment>(e => e.StudentId == student.Id && e.Year == request.Year, cancellationToken)).FirstOrDefault() is { } current)
        {
            current.MoveTo(stream.Id);
        }
        else
        {
            store.Add(new Enrolment(student.Id, request.Year, stream.Id));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(student, cancellationToken);
    }

    public async Task<Result<StudentDto>> LeaveAsync(string admissionNo, LeaveStudentRequest request, CancellationToken cancellationToken)
    {
        if (await StudentAsync(admissionNo, cancellationToken) is not { } student)
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var left = student.Leave(request.Status, request.On);
        if (left.IsFailure)
        {
            return left.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(student, cancellationToken);
    }

    /// <summary>
    /// End of year: each active student moves to the next grade (level + 1) in the stream of the same name; students in the
    /// top grade graduate. Students already enrolled for next year are left alone, so a rerun is safe.
    /// </summary>
    public async Task<Result<PromotionDto>> PromoteAsync(PromoteRequest request, CancellationToken cancellationToken)
    {
        var to = request.FromYear + 1;
        var grades = (await store.ListAsync<Grade>(null, cancellationToken)).ToDictionary(g => g.Id);
        var streams = await store.ListAsync<ClassStream>(null, cancellationToken);
        var current = await store.ListAsync<Enrolment>(e => e.Year == request.FromYear, cancellationToken);
        var already = (await store.ListAsync<Enrolment>(e => e.Year == to, cancellationToken)).Select(e => e.StudentId).ToHashSet();
        var ids = current.Select(e => e.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        var topLevel = grades.Values.Where(g => g.IsActive).Max(g => (int?)g.Level);
        int promoted = 0, graduated = 0;
        var unplaced = new List<string>();
        foreach (var e in current.Where(e => !already.Contains(e.StudentId) && students[e.StudentId].Status == StudentStatus.Active))
        {
            var stream = streams.First(s => s.Id == e.StreamId);
            var grade = grades[stream.GradeId];
            if (grade.Level == topLevel)
            {
                students[e.StudentId].Leave(StudentStatus.Graduated, clock.Today < students[e.StudentId].AdmittedOn ? students[e.StudentId].AdmittedOn : clock.Today);
                graduated++;
                continue;
            }

            var next = grades.Values.Where(g => g.IsActive && g.Level == grade.Level + 1).Select(g => streams.FirstOrDefault(s => s.GradeId == g.Id && s.IsActive && s.Name == stream.Name)).FirstOrDefault(s => s is not null);
            if (next is null)
            {
                unplaced.Add(students[e.StudentId].AdmissionNo);
                continue;
            }

            store.Add(new Enrolment(e.StudentId, to, next.Id));
            promoted++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new PromotionDto(to, promoted, graduated, unplaced);
    }

    public async Task<Result<FeeStructureDto>> GetFeeStructureAsync(string termCode, string gradeCode, CancellationToken cancellationToken)
    {
        var found = await StructureAsync(termCode, gradeCode, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (term, grade, structure) = found.Value;
        return structure is null ? EduErrors.NotFound("Fee structure", $"{term.Code} {grade.Code}") : ToDto(structure, term, grade);
    }

    public async Task<Result<FeeStructureDto>> SetFeeStructureAsync(SetFeeStructureRequest request, CancellationToken cancellationToken)
    {
        var found = await StructureAsync(request.TermCode, request.GradeCode, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (term, grade, structure) = found.Value;
        var lines = (request.Lines ?? []).Select(l => (l.Description, l.IncomeAccountCode, l.Amount, l.BoardersOnly, l.Optional)).ToList();
        if (structure is null)
        {
            var created = FeeStructure.Create(term.Id, grade.Id, lines);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(structure = created.Value);
        }
        else if (structure.Billed)
        {
            return EduErrors.StructureBilled(term.Code, grade.Code);
        }
        else
        {
            var replaced = structure.Replace(lines);
            if (replaced.IsFailure)
            {
                return replaced.Error;
            }
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? ToDto(structure, term, grade) : EduErrors.Exists("Fee structure", $"{term.Code} {grade.Code}");
    }

    /// <summary>
    /// A fee slab: the same lines for every grade from one level to another in a term (e.g. Grade 1-3 pay this). Refused
    /// as a whole when any of those grades is already billed.
    /// </summary>
    public async Task<Result<IReadOnlyList<FeeStructureDto>>> SetFeeSlabAsync(SetFeeSlabRequest request, CancellationToken cancellationToken)
    {
        if (await TermAsync(request.TermCode, cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        if (await GradeAsync(request.FromGradeCode, cancellationToken) is not { } from)
        {
            return EduErrors.NotFound("Grade", request.FromGradeCode);
        }

        if (await GradeAsync(request.ToGradeCode, cancellationToken) is not { } to)
        {
            return EduErrors.NotFound("Grade", request.ToGradeCode);
        }

        var (low, high) = from.Level <= to.Level ? (from.Level, to.Level) : (to.Level, from.Level);
        var grades = (await store.ListAsync<Grade>(g => g.Level >= low && g.Level <= high, cancellationToken)).OrderBy(g => g.Level).ToList();
        var ids = grades.Select(g => g.Id).ToList();
        var billed = (await store.ListAsync<FeeStructure>(f => f.TermId == term.Id && ids.Contains(f.GradeId) && f.Billed, cancellationToken)).FirstOrDefault();
        if (billed is not null)
        {
            return EduErrors.StructureBilled(term.Code, grades.First(g => g.Id == billed.GradeId).Code);
        }

        var result = new List<FeeStructureDto>();
        foreach (var grade in grades)
        {
            var set = await SetFeeStructureAsync(new(term.Code, grade.Code, request.Lines), cancellationToken);
            if (set.IsFailure)
            {
                return set.Error;
            }

            result.Add(set.Value);
        }

        return result;
    }

    /// <summary>
    /// Starts a new term's fees from another term's: every grade's lines copied, optionally raised by a percentage (rounded
    /// to whole shillings). Grades that already have a structure in the new term are left as they are.
    /// </summary>
    public async Task<Result<IReadOnlyList<FeeStructureDto>>> CopyFeeStructuresAsync(CopyFeeStructuresRequest request, CancellationToken cancellationToken)
    {
        if (await TermAsync(request.FromTermCode, cancellationToken) is not { } source)
        {
            return EduErrors.NotFound("Term", request.FromTermCode);
        }

        if (await TermAsync(request.ToTermCode, cancellationToken) is not { } target)
        {
            return EduErrors.NotFound("Term", request.ToTermCode);
        }

        if (source.Id == target.Id || request.IncreasePercent is < -100 or > 1000)
        {
            return EduErrors.Invalid("Copy fees: two different terms and an increase between -100% and 1000%.");
        }

        var factor = 1 + (request.IncreasePercent ?? 0) / 100;
        var existing = (await store.ListAsync<FeeStructure>(f => f.TermId == target.Id, cancellationToken)).Select(f => f.GradeId).ToHashSet();
        var grades = (await store.ListAsync<Grade>(null, cancellationToken)).ToDictionary(g => g.Id);
        var result = new List<FeeStructureDto>();
        foreach (var from in (await store.ListAsync<FeeStructure>(f => f.TermId == source.Id, cancellationToken)).Where(f => !existing.Contains(f.GradeId)).OrderBy(f => grades[f.GradeId].Level))
        {
            var lines = from.Lines.Select(l => (l.Description, l.IncomeAccountCode, Math.Max(1, decimal.Round(l.Amount * factor, 0, MidpointRounding.AwayFromZero)), l.BoardersOnly, l.Optional)).ToList();
            var created = FeeStructure.Create(target.Id, from.GradeId, lines);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            result.Add(ToDto(created.Value, target, grades[from.GradeId]));
        }

        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? result : EduErrors.Exists("Fee structure", target.Code);
    }

    /// <summary>
    /// Bills each enrolled active student the lines they owe for the term and were not yet charged: the first run raises the
    /// term invoice (reference "FEES-term-admno"), a later run a top-up invoice ("...-2") for lines owed since (became a
    /// boarder, opted into an optional item). Bursaries come off each invoice. Safe to rerun: nothing owed is skipped, and an
    /// invoice found in AR by reference is recorded instead of raised again.
    /// </summary>
    public async Task<Result<BillingRunDto>> BillFeesAsync(BillFeesRequest request, CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.CurrencyCode) || string.IsNullOrWhiteSpace(o.ReceivableAccountCode))
        {
            return EduErrors.FeesNotConfigured;
        }

        if (await TermAsync(request.TermCode, cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        Grade? only = null;
        if (!string.IsNullOrWhiteSpace(request.GradeCode) && (only = await GradeAsync(request.GradeCode, cancellationToken)) is null)
        {
            return EduErrors.NotFound("Grade", request.GradeCode);
        }

        var structures = (await store.ListAsync<FeeStructure>(f => f.TermId == term.Id, cancellationToken)).Where(f => only is null || f.GradeId == only.Id).ToDictionary(f => f.GradeId);
        if (structures.Count == 0)
        {
            return EduErrors.NotFound("Fee structure", $"{term.Code} {only?.Code}".Trim());
        }

        var streams = (await store.ListAsync<ClassStream>(null, cancellationToken)).ToDictionary(s => s.Id, s => s.GradeId);
        var enrolments = (await store.ListAsync<Enrolment>(e => e.Year == term.Year, cancellationToken)).Where(e => structures.ContainsKey(streams[e.StreamId])).ToList();
        var billings = (await store.ListAsync<FeeBilling>(b => b.TermId == term.Id, cancellationToken)).ToLookup(b => b.StudentId);
        var ids = enrolments.Select(e => e.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id) && s.Status == StudentStatus.Active, cancellationToken)).ToDictionary(s => s.Id);
        var boarders = (await store.ListAsync<BoardingAllocation>(b => b.TermId == term.Id, cancellationToken)).Select(b => b.StudentId).ToHashSet();
        var optIns = (await store.ListAsync<FeeOptIn>(f => f.TermId == term.Id, cancellationToken)).Select(f => (f.StudentId, f.Item)).ToHashSet();
        var bursaries = (await store.ListAsync<Bursary>(b => b.TermId == term.Id, cancellationToken)).ToLookup(b => b.StudentId);

        int done = 0, skipped = 0;
        decimal amount = 0, discounted = 0;
        var failed = new List<BillingFailure>();
        foreach (var e in enrolments.Where(e => students.ContainsKey(e.StudentId)).OrderBy(e => students[e.StudentId].AdmissionNo))
        {
            var student = students[e.StudentId];
            var structure = structures[streams[e.StreamId]];
            var earlier = billings[student.Id].ToList();
            var charged = earlier.SelectMany(b => b.Items).Select(i => i.Description.ToUpperInvariant()).ToHashSet();
            var owed = structure.Lines.Where(l => (!l.BoardersOnly || boarders.Contains(student.Id)) && (!l.Optional || optIns.Contains((student.Id, l.Key))) && !charged.Contains(l.Key)).ToList();
            if (owed.Count == 0 || earlier.Any(b => b.Items.Count == 0)) // billed before items were kept: treated as complete
            {
                skipped++;
                continue;
            }

            var sequence = earlier.Count + 1;
            var reference = sequence == 1 ? $"FEES-{term.Code}-{student.AdmissionNo}" : $"FEES-{term.Code}-{student.AdmissionNo}-{sequence}";
            var grants = bursaries[student.Id].ToList();
            var (lines, discount, fixedDiscount) = FeeCalculator.Apply([.. owed.Select(l => (l.Description, l.IncomeAccountCode, l.Amount))],
                grants.Sum(g => g.Percent ?? 0), grants.Sum(g => g.Amount ?? 0) - earlier.Sum(b => b.FixedDiscount));

            string number = string.Empty;
            decimal gross = 0;
            if (lines.Any(l => l.Charged > 0))
            {
                var ensured = await customers.EnsureCustomerAsync(new(student.CustomerCode, student.FullName, o.CurrencyCode, o.ReceivableAccountCode), cancellationToken);
                if (ensured.IsFailure)
                {
                    failed.Add(new(student.AdmissionNo, ensured.Error.Code, ensured.Error.Message));
                    continue;
                }

                if (await receivables.FindInvoiceAsync(student.CustomerCode, reference, cancellationToken) is { } existing)
                {
                    (number, gross) = (existing.Number, existing.GrossTotal);
                }
                else
                {
                    var invoice = await receivables.CreateInvoiceAsync(new(student.CustomerCode, term.StartDate < clock.Today ? clock.Today : term.StartDate, reference,
                        $"{term.Name} fees{(sequence == 1 ? string.Empty : " (additional)")} - {student.FullName} ({student.AdmissionNo})"
                            + (discount > 0 ? $"; bursary {discount:0.00} ({string.Join(", ", grants.Select(g => g.Name))})" : string.Empty),
                        [.. lines.Where(l => l.Charged > 0).Select(l => new ArInvoiceLineInput(l.Description, l.IncomeAccountCode, 1, l.Charged, null))], "edu"), cancellationToken);
                    if (invoice.IsFailure)
                    {
                        failed.Add(new(student.AdmissionNo, invoice.Error.Code, invoice.Error.Message));
                        continue;
                    }

                    (number, gross) = (invoice.Value.Number, invoice.Value.GrossTotal);
                }
            }

            store.Add(new FeeBilling(term.Id, student.Id, sequence, number, gross, discount, fixedDiscount, lines.Select(l => (l.Description, l.Charged))));
            structure.MarkBilled();
            await unitOfWork.SaveChangesAsync(cancellationToken); // per student: a crash mid-run loses nothing
            done++;
            amount += gross;
            discounted += discount;
        }

        return new BillingRunDto(done, skipped, amount, failed, discounted);
    }

    internal async Task<Term?> TermAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<Term>(t => t.Code == Norm(code), ct)).FirstOrDefault();

    internal async Task<Grade?> GradeAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<Grade>(g => g.Code == Norm(code), ct)).FirstOrDefault();

    internal async Task<ClassStream?> StreamAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<ClassStream>(s => s.Code == Norm(code), ct)).FirstOrDefault();

    internal async Task<Subject?> SubjectAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<Subject>(s => s.Code == Norm(code), ct)).FirstOrDefault();

    internal async Task<Student?> StudentAsync(string? admissionNo, CancellationToken ct) =>
        (await store.ListAsync<Student>(s => s.AdmissionNo == Norm(admissionNo), ct)).FirstOrDefault();

    internal static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    private async Task<Dictionary<Guid, ClassStream>> VisibleStreamsAsync(CancellationToken ct) =>
        (await store.ListAsync<ClassStream>(null, ct)).Where(s => currentUser.CanSeeOrgUnit(s.Campus)).ToDictionary(s => s.Id);

    private async Task<Result<(Term Term, Grade Grade, FeeStructure? Structure)>> StructureAsync(string termCode, string gradeCode, CancellationToken ct)
    {
        if (await TermAsync(termCode, ct) is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        if (await GradeAsync(gradeCode, ct) is not { } grade)
        {
            return EduErrors.NotFound("Grade", gradeCode);
        }

        return (term, grade, (await store.ListAsync<FeeStructure>(f => f.TermId == term.Id && f.GradeId == grade.Id, ct)).FirstOrDefault());
    }

    private async Task<Result<T>> AddAsync<TEntity, T>(TEntity entity, string code, T dto, CancellationToken ct)
        where TEntity : Entity
    {
        store.Add(entity);
        return await unitOfWork.TrySaveChangesAsync(ct) ? dto : EduErrors.Exists(typeof(TEntity).Name, code);
    }

    private async Task<StudentDto> DtoAsync(Student s, CancellationToken ct)
    {
        var enrolment = (await store.ListAsync<Enrolment>(e => e.StudentId == s.Id, ct)).OrderByDescending(e => e.Year).FirstOrDefault();
        var streams = (await store.ListAsync<ClassStream>(null, ct)).ToDictionary(x => x.Id);
        var grades = (await store.ListAsync<Grade>(null, ct)).ToDictionary(g => g.Id, g => g.Code);
        return ToDto(s, enrolment, streams, grades);
    }

    private static StudentDetails Details(string first, string last, string? other, string? gender, DateOnly? dob, string? guardian, string? phone, string? email) =>
        new(first, last, other, string.IsNullOrWhiteSpace(gender) ? null : gender.Trim().ToUpperInvariant(), dob, guardian, phone, email);

    private static StudentDto ToDto(Student s, Enrolment? e, IReadOnlyDictionary<Guid, ClassStream> streams, IReadOnlyDictionary<Guid, string> grades)
    {
        var stream = e is not null && streams.TryGetValue(e.StreamId, out var x) ? x : null;
        return new(s.Id, s.AdmissionNo, s.FullName, s.FirstName, s.LastName, s.OtherNames, s.Gender, s.DateOfBirth, s.GuardianName, s.GuardianPhone,
            s.GuardianEmail, s.AdmittedOn, s.Status, s.LeftOn, s.CustomerCode, e?.Year, stream is null ? null : grades[stream.GradeId], stream?.Code);
    }

    private static TermDto ToDto(Term t) => new(t.Id, t.Code, t.Year, t.Number, t.Name, t.StartDate, t.EndDate);

    private static GradeDto ToDto(Grade g, IEnumerable<ClassStream> streams) =>
        new(g.Id, g.Code, g.Name, g.Level, g.IsActive, [.. streams.Where(s => s.GradeId == g.Id).OrderBy(s => s.Name).Select(s => ToDto(s, g.Code))]);

    private static StreamDto ToDto(ClassStream s, string gradeCode) => new(s.Id, s.Code, gradeCode, s.Name, s.Campus, s.IsActive);

    private static ScaleDto ToDto(GradingScale s) => new(s.Code, s.Name, [.. s.Bands.OrderByDescending(b => b.Min).Select(b => new GradeBandInput(b.Min, b.Grade, b.Points, b.Remark))]);

    internal static FeeStructureDto ToDto(FeeStructure f, Term t, Grade g) =>
        new(t.Code, g.Code, f.Billed, f.Total, [.. f.Lines.OrderBy(l => l.Optional).ThenBy(l => l.BoardersOnly).ThenByDescending(l => l.Amount).ThenBy(l => l.Description).Select(l => new FeeLineInput(l.Description, l.IncomeAccountCode, l.Amount, l.BoardersOnly, l.Optional))]);
}
