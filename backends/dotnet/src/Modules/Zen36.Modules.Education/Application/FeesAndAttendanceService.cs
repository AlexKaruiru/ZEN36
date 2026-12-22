using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;
using static Zen36.Modules.Education.Application.SchoolService;

namespace Zen36.Modules.Education.Application;

public sealed record SetFeeOptionsRequest(string TermCode, string AdmissionNo, IReadOnlyList<string>? Items);

public sealed record FeeOptionsDto(string TermCode, string AdmissionNo, IReadOnlyList<string> Available, IReadOnlyList<string> Taken);

public sealed record AddBursaryRequest(string TermCode, string AdmissionNo, string Name, decimal? Percent, decimal? Amount);

public sealed record BursaryDto(string TermCode, string AdmissionNo, string StudentName, string Name, decimal? Percent, decimal? Amount);

public sealed record StatementItemDto(string Description, decimal Charged);

public sealed record StatementInvoiceDto(string TermCode, int Sequence, string? InvoiceNumber, DateTimeOffset BilledAt, decimal Amount, decimal Discount, IReadOnlyList<StatementItemDto> Items);

/// <summary>What the school billed the student (payments and balances are in AR under the student's customer code).</summary>
public sealed record FeeStatementDto(string AdmissionNo, string Name, string CustomerCode, decimal Billed, decimal Discount, IReadOnlyList<StatementInvoiceDto> Invoices);

public sealed record AttendanceInput(string AdmissionNo, AttendanceStatus Status, string? Note = null);

public sealed record TakeRegisterRequest(string StreamCode, DateOnly Date, IReadOnlyList<AttendanceInput>? Marks);

public sealed record RegisterLineDto(string AdmissionNo, string Name, AttendanceStatus? Status, string? Note);

public sealed record RegisterDto(string StreamCode, DateOnly Date, int Present, int Absent, int Late, int Excused, int NotMarked, IReadOnlyList<RegisterLineDto> Students);

public sealed record AttendanceSummaryDto(string AdmissionNo, string Name, string StreamCode, int Days, int Present, int Late, int Absent, int Excused, decimal Rate);

public interface IFeeAccountService
{
    Task<Result<FeeOptionsDto>> GetOptionsAsync(string termCode, string admissionNo, CancellationToken cancellationToken);

    Task<Result<FeeOptionsDto>> SetOptionsAsync(SetFeeOptionsRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BursaryDto>>> ListBursariesAsync(string termCode, CancellationToken cancellationToken);

    Task<Result<BursaryDto>> AddBursaryAsync(AddBursaryRequest request, CancellationToken cancellationToken);

    Task<Result> RemoveBursaryAsync(string termCode, string admissionNo, string name, CancellationToken cancellationToken);

    Task<Result<FeeStatementDto>> StatementAsync(string admissionNo, CancellationToken cancellationToken);
}

public interface IAttendanceService
{
    Task<Result<RegisterDto>> TakeAsync(TakeRegisterRequest request, CancellationToken cancellationToken);

    Task<Result<RegisterDto>> RegisterAsync(string streamCode, DateOnly date, CancellationToken cancellationToken);

    /// <summary>Per student over the term's days so far: a stream, or one student when admissionNo is given.</summary>
    Task<Result<IReadOnlyList<AttendanceSummaryDto>>> SummaryAsync(string termCode, string? streamCode, string? admissionNo, CancellationToken cancellationToken);
}

public sealed class FeeAccountService(IEducationRepository store, IEducationUnitOfWork unitOfWork, ICurrentUser currentUser) : IFeeAccountService
{
    public async Task<Result<FeeOptionsDto>> GetOptionsAsync(string termCode, string admissionNo, CancellationToken cancellationToken)
    {
        var found = await FindAsync(termCode, admissionNo, cancellationToken);
        return found.IsFailure ? found.Error : await DtoAsync(found.Value.Term, found.Value.Student, found.Value.Optional, cancellationToken);
    }

    /// <summary>Replaces the student's optional items for the term. An item already billed cannot be dropped (credit it in AR).</summary>
    public async Task<Result<FeeOptionsDto>> SetOptionsAsync(SetFeeOptionsRequest request, CancellationToken cancellationToken)
    {
        var found = await FindAsync(request.TermCode, request.AdmissionNo, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (term, student, optional) = found.Value;
        var wanted = (request.Items ?? []).Select(i => (i ?? string.Empty).Trim().ToUpperInvariant()).Distinct().ToList();
        if (wanted.FirstOrDefault(w => !optional.Contains(w)) is { } unknown)
        {
            return EduErrors.Invalid($"'{unknown}' is not an optional fee item of the student's grade this term.");
        }

        var billed = (await store.ListAsync<FeeBilling>(b => b.TermId == term.Id && b.StudentId == student.Id, cancellationToken))
            .SelectMany(b => b.Items).Select(i => i.Description.ToUpperInvariant()).ToHashSet();
        var current = await store.ListAsync<FeeOptIn>(f => f.TermId == term.Id && f.StudentId == student.Id, cancellationToken);
        if (current.FirstOrDefault(c => !wanted.Contains(c.Item) && billed.Contains(c.Item)) is { } kept)
        {
            return Error.Rule("edu.item_billed", $"{kept.Item} is already billed to {student.AdmissionNo}: credit it in receivables instead.");
        }

        foreach (var c in current.Where(c => !wanted.Contains(c.Item)))
        {
            store.Remove(c);
        }

        foreach (var w in wanted.Where(w => current.All(c => c.Item != w)))
        {
            store.Add(new FeeOptIn(term.Id, student.Id, w));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(term, student, optional, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<BursaryDto>>> ListBursariesAsync(string termCode, CancellationToken cancellationToken)
    {
        if ((await store.ListAsync<Term>(t => t.Code == Norm(termCode), cancellationToken)).FirstOrDefault() is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var grants = await store.ListAsync<Bursary>(b => b.TermId == term.Id, cancellationToken);
        var ids = grants.Select(g => g.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        return grants.Select(g => Dto(term, students[g.StudentId], g)).OrderBy(b => b.AdmissionNo).ThenBy(b => b.Name).ToList();
    }

    public async Task<Result<BursaryDto>> AddBursaryAsync(AddBursaryRequest request, CancellationToken cancellationToken)
    {
        var found = await FindAsync(request.TermCode, request.AdmissionNo, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (term, student, _) = found.Value;
        var created = Bursary.Create(term.Id, student.Id, request.Name, request.Percent, request.Amount);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(term, student, created.Value) : EduErrors.Exists("Bursary", $"{request.Name} for {student.AdmissionNo}");
    }

    /// <summary>Stops the bursary for invoices not yet raised.</summary>
    public async Task<Result> RemoveBursaryAsync(string termCode, string admissionNo, string name, CancellationToken cancellationToken)
    {
        var found = await FindAsync(termCode, admissionNo, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (term, student, _) = found.Value;
        var key = (name ?? string.Empty).Trim().ToUpperInvariant();
        var grant = (await store.ListAsync<Bursary>(b => b.TermId == term.Id && b.StudentId == student.Id, cancellationToken)).FirstOrDefault(b => b.Name.ToUpperInvariant() == key);
        if (grant is null)
        {
            return EduErrors.NotFound("Bursary", $"{name} for {student.AdmissionNo}");
        }

        store.Remove(grant);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<FeeStatementDto>> StatementAsync(string admissionNo, CancellationToken cancellationToken)
    {
        if ((await store.ListAsync<Student>(s => s.AdmissionNo == Norm(admissionNo), cancellationToken)).FirstOrDefault() is not { } student || !await VisibleAsync(student.Id, cancellationToken))
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var billings = await store.ListAsync<FeeBilling>(b => b.StudentId == student.Id, cancellationToken);
        var termIds = billings.Select(b => b.TermId).ToList();
        var terms = (await store.ListAsync<Term>(t => termIds.Contains(t.Id), cancellationToken)).ToDictionary(t => t.Id);
        var invoices = billings.OrderBy(b => terms[b.TermId].StartDate).ThenBy(b => b.Sequence)
            .Select(b => new StatementInvoiceDto(terms[b.TermId].Code, b.Sequence, b.InvoiceNumber.Length == 0 ? null : b.InvoiceNumber, b.CreatedAt, b.Amount, b.Discount,
                [.. b.Items.Select(i => new StatementItemDto(i.Description, i.Charged))])).ToList();
        return new FeeStatementDto(student.AdmissionNo, student.FullName, student.CustomerCode, invoices.Sum(i => i.Amount), invoices.Sum(i => i.Discount), invoices);
    }

    private async Task<Result<(Term Term, Student Student, HashSet<string> Optional)>> FindAsync(string termCode, string admissionNo, CancellationToken ct)
    {
        if ((await store.ListAsync<Term>(t => t.Code == Norm(termCode), ct)).FirstOrDefault() is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        if ((await store.ListAsync<Student>(s => s.AdmissionNo == Norm(admissionNo), ct)).FirstOrDefault() is not { } student || !await VisibleAsync(student.Id, ct))
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var enrolment = (await store.ListAsync<Enrolment>(e => e.StudentId == student.Id && e.Year == term.Year, ct)).FirstOrDefault();
        var stream = enrolment is null ? null : (await store.ListAsync<ClassStream>(s => s.Id == enrolment.StreamId, ct)).FirstOrDefault();
        var structure = stream is null ? null : (await store.ListAsync<FeeStructure>(f => f.TermId == term.Id && f.GradeId == stream.GradeId, ct)).FirstOrDefault();
        return (term, student, structure?.Lines.Where(l => l.Optional).Select(l => l.Key).ToHashSet() ?? []);
    }

    /// <summary>Campus scope: a student is seen through their latest enrolment's stream.</summary>
    private async Task<bool> VisibleAsync(Guid studentId, CancellationToken ct)
    {
        var enrolment = (await store.ListAsync<Enrolment>(e => e.StudentId == studentId, ct)).MaxBy(e => e.Year);
        return enrolment is null || (await store.ListAsync<ClassStream>(s => s.Id == enrolment.StreamId, ct)).FirstOrDefault() is not { } s || currentUser.CanSeeOrgUnit(s.Campus);
    }

    private async Task<FeeOptionsDto> DtoAsync(Term term, Student student, HashSet<string> optional, CancellationToken ct) =>
        new(term.Code, student.AdmissionNo, [.. optional.Order()],
            [.. (await store.ListAsync<FeeOptIn>(f => f.TermId == term.Id && f.StudentId == student.Id, ct)).Select(f => f.Item).Order()]);

    private static BursaryDto Dto(Term t, Student s, Bursary b) => new(t.Code, s.AdmissionNo, s.FullName, b.Name, b.Percent, b.Amount);
}

public sealed class AttendanceService(IEducationRepository store, IEducationUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock) : IAttendanceService
{
    /// <summary>Anyone may take any register with this; without it only the stream's class teacher.</summary>
    public const string ManageStudents = "edu.students.manage";

    public async Task<Result<RegisterDto>> TakeAsync(TakeRegisterRequest request, CancellationToken cancellationToken)
    {
        if (await StreamAsync(request.StreamCode, cancellationToken) is not { } stream)
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        if (request.Date > clock.Today)
        {
            return EduErrors.Invalid("The register cannot be taken for a future date.");
        }

        var classTeacher = (await store.ListAsync<TeachingAssignment>(a => a.Year == request.Date.Year && a.StreamId == stream.Id && a.SubjectId == null, cancellationToken)).FirstOrDefault();
        if (!currentUser.HasPermission(ManageStudents) && !string.Equals(classTeacher?.UserName, currentUser.UserName, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Forbidden("edu.not_class_teacher", $"Only the class teacher of {stream.Code} takes its register.");
        }

        var marks = request.Marks ?? [];
        if (marks.Count is 0 or > 500 || marks.Any(m => !Enum.IsDefined(m.Status) || m.Note?.Trim().Length > 200)
            || marks.Select(m => Norm(m.AdmissionNo)).Distinct().Count() != marks.Count)
        {
            return EduErrors.Invalid("Register: 1-500 students once each, a status (Present, Absent, Late, Excused) and notes up to 200 characters.");
        }

        var roll = await RollAsync(stream, request.Date.Year, cancellationToken);
        if (marks.FirstOrDefault(m => !roll.ContainsKey(Norm(m.AdmissionNo))) is { } stranger)
        {
            return EduErrors.Invalid($"{stranger.AdmissionNo} is not an active student of {stream.Code} in {request.Date.Year}.");
        }

        var ids = roll.Values.Select(s => s.Id).ToList();
        var existing = (await store.ListAsync<AttendanceMark>(a => a.Date == request.Date && ids.Contains(a.StudentId), cancellationToken)).ToDictionary(a => a.StudentId);
        foreach (var m in marks)
        {
            var student = roll[Norm(m.AdmissionNo)];
            if (existing.TryGetValue(student.Id, out var mark))
            {
                mark.Set(stream.Id, m.Status, m.Note, currentUser.UserName ?? string.Empty);
            }
            else
            {
                store.Add(new AttendanceMark(request.Date, stream.Id, student.Id, m.Status, m.Note, currentUser.UserName ?? string.Empty));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await RegisterAsync(stream.Code, request.Date, cancellationToken);
    }

    public async Task<Result<RegisterDto>> RegisterAsync(string streamCode, DateOnly date, CancellationToken cancellationToken)
    {
        if (await StreamAsync(streamCode, cancellationToken) is not { } stream)
        {
            return EduErrors.NotFound("Stream", streamCode);
        }

        var roll = await RollAsync(stream, date.Year, cancellationToken);
        var ids = roll.Values.Select(s => s.Id).ToList();
        var marks = (await store.ListAsync<AttendanceMark>(a => a.Date == date && ids.Contains(a.StudentId), cancellationToken)).ToDictionary(a => a.StudentId);
        var lines = roll.Values.OrderBy(s => s.AdmissionNo)
            .Select(s => marks.TryGetValue(s.Id, out var m) ? new RegisterLineDto(s.AdmissionNo, s.FullName, m.Status, m.Note) : new RegisterLineDto(s.AdmissionNo, s.FullName, null, null)).ToList();
        int Count(AttendanceStatus st) => lines.Count(l => l.Status == st);
        return new RegisterDto(stream.Code, date, Count(AttendanceStatus.Present), Count(AttendanceStatus.Absent), Count(AttendanceStatus.Late), Count(AttendanceStatus.Excused),
            lines.Count(l => l.Status is null), lines);
    }

    public async Task<Result<IReadOnlyList<AttendanceSummaryDto>>> SummaryAsync(string termCode, string? streamCode, string? admissionNo, CancellationToken cancellationToken)
    {
        if ((await store.ListAsync<Term>(t => t.Code == Norm(termCode), cancellationToken)).FirstOrDefault() is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var streams = (await store.ListAsync<ClassStream>(null, cancellationToken)).Where(s => currentUser.CanSeeOrgUnit(s.Campus)).ToDictionary(s => s.Id);
        var enrolments = (await store.ListAsync<Enrolment>(e => e.Year == term.Year, cancellationToken)).Where(e => streams.ContainsKey(e.StreamId)).ToList();
        if (!string.IsNullOrWhiteSpace(streamCode))
        {
            if (streams.Values.FirstOrDefault(s => s.Code == Norm(streamCode)) is not { } stream)
            {
                return EduErrors.NotFound("Stream", streamCode);
            }

            enrolments = [.. enrolments.Where(e => e.StreamId == stream.Id)];
        }

        var ids = enrolments.Select(e => e.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        if (!string.IsNullOrWhiteSpace(admissionNo))
        {
            enrolments = [.. enrolments.Where(e => students[e.StudentId].AdmissionNo == Norm(admissionNo))];
            if (enrolments.Count == 0)
            {
                return EduErrors.NotFound("Student", admissionNo);
            }
        }

        var to = term.EndDate < clock.Today ? term.EndDate : clock.Today;
        var marks = (await store.ListAsync<AttendanceMark>(a => ids.Contains(a.StudentId) && a.Date >= term.StartDate && a.Date <= to, cancellationToken)).ToLookup(a => a.StudentId);
        return enrolments.Select(e =>
        {
            var s = students[e.StudentId];
            var m = marks[s.Id].ToList();
            int Count(AttendanceStatus st) => m.Count(x => x.Status == st);
            var present = Count(AttendanceStatus.Present) + Count(AttendanceStatus.Late);
            return new AttendanceSummaryDto(s.AdmissionNo, s.FullName, streams[e.StreamId].Code, m.Count, Count(AttendanceStatus.Present), Count(AttendanceStatus.Late),
                Count(AttendanceStatus.Absent), Count(AttendanceStatus.Excused), m.Count == 0 ? 0 : ResultsEngine.Round(100m * present / m.Count));
        }).OrderBy(x => x.StreamCode).ThenBy(x => x.AdmissionNo).ToList();
    }

    private async Task<ClassStream?> StreamAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<ClassStream>(s => s.Code == Norm(code), ct)).FirstOrDefault(s => currentUser.CanSeeOrgUnit(s.Campus));

    private async Task<Dictionary<string, Student>> RollAsync(ClassStream stream, int year, CancellationToken ct)
    {
        var ids = (await store.ListAsync<Enrolment>(e => e.Year == year && e.StreamId == stream.Id, ct)).Select(e => e.StudentId).ToList();
        return (await store.ListAsync<Student>(s => ids.Contains(s.Id) && s.Status == StudentStatus.Active, ct)).ToDictionary(s => s.AdmissionNo);
    }
}
