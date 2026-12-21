using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

public sealed record DutyTeacherInput(string StaffNo, string Name);

public sealed record AwayInput(string StaffNo, DateOnly From, DateOnly To);

/// <summary>Teachers null = every teacher with a teaching assignment in the term's year. Away: leave, courses, sick days.</summary>
public sealed record CreateDutyRosterRequest(
    string Code, string Name, string TermCode, DateOnly? StartDate, DateOnly? EndDate, int TeachersPerSlot, DutySlotLength SlotLength,
    IReadOnlyList<DutyTeacherInput>? Teachers, IReadOnlyList<AwayInput>? Away);

/// <summary>Replans every slot from FromDate (e.g. a teacher went on leave); earlier slots stay and count towards fairness.</summary>
public sealed record RegenerateRosterRequest(DateOnly FromDate, IReadOnlyList<DutyTeacherInput>? Teachers, IReadOnlyList<AwayInput>? Away);

public sealed record SwapDutyRequest(DateOnly Date, string FromStaffNo, string ToStaffNo, string ToName);

public sealed record DutySlotDto(DateOnly From, DateOnly To, IReadOnlyList<DutyTeacherInput> Teachers);

public sealed record DutyRosterDto(
    string Code, string Name, string TermCode, DateOnly StartDate, DateOnly EndDate, int TeachersPerSlot, DutySlotLength SlotLength,
    IReadOnlyList<DutySlotDto> Slots, IReadOnlyList<DateOnly> ShortSlots);

public sealed record OnDutyDto(string RosterCode, string RosterName, DateOnly From, DateOnly To, string StaffNo, string TeacherName);

public sealed record CreateDormitoryRequest(string Code, string Name, string? Gender, int Capacity, string? Campus);

public sealed record ChangeDormitoryRequest(int Capacity, bool IsActive);

public sealed record DormitoryDto(Guid Id, string Code, string Name, string? Gender, int Capacity, string? Campus, bool IsActive);

public sealed record AllocateBedRequest(string AdmissionNo, string TermCode, string DormitoryCode, string? BedNo);

public sealed record RollOverRequest(string FromTermCode, string ToTermCode);

public sealed record RollOverDto(int Copied, int AlreadyAllocated, IReadOnlyList<string> NotCopied);

public sealed record BoarderDto(string AdmissionNo, string Name, string? Gender, string DormitoryCode, string DormitoryName, string? BedNo);

public sealed record OccupancyDto(string DormitoryCode, string DormitoryName, string? Gender, int Capacity, int Occupied, int Free);

public sealed record CreateExeatRequest(string AdmissionNo, DateTimeOffset ExpectedBack, string Reason, string? CollectedBy);

public sealed record ExeatDto(Guid Id, string AdmissionNo, string Name, DateTimeOffset LeftAt, DateTimeOffset ExpectedBack, string Reason, string? CollectedBy, DateTimeOffset? ReturnedAt, bool Overdue);

public interface IBoardingService
{
    Task<Result<DutyRosterDto>> CreateRosterAsync(CreateDutyRosterRequest request, CancellationToken cancellationToken);

    Task<Result<DutyRosterDto>> GetRosterAsync(string code, CancellationToken cancellationToken);

    Task<Result<DutyRosterDto>> RegenerateAsync(string code, RegenerateRosterRequest request, CancellationToken cancellationToken);

    Task<Result<DutyRosterDto>> SwapAsync(string code, SwapDutyRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<OnDutyDto>> OnDutyAsync(DateOnly date, CancellationToken cancellationToken);

    Task<IReadOnlyList<DormitoryDto>> ListDormitoriesAsync(CancellationToken cancellationToken);

    Task<Result<DormitoryDto>> CreateDormitoryAsync(CreateDormitoryRequest request, CancellationToken cancellationToken);

    Task<Result<DormitoryDto>> ChangeDormitoryAsync(string code, ChangeDormitoryRequest request, CancellationToken cancellationToken);

    Task<Result<BoarderDto>> AllocateAsync(AllocateBedRequest request, CancellationToken cancellationToken);

    Task<Result<bool>> MakeDayScholarAsync(string admissionNo, string termCode, CancellationToken cancellationToken);

    Task<Result<RollOverDto>> RollOverAsync(RollOverRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BoarderDto>>> ListBoardersAsync(string termCode, string? dormitoryCode, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<OccupancyDto>>> OccupancyAsync(string termCode, CancellationToken cancellationToken);

    Task<Result<ExeatDto>> SendOutAsync(CreateExeatRequest request, CancellationToken cancellationToken);

    Task<Result<ExeatDto>> ReturnAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExeatDto>> OutNowAsync(CancellationToken cancellationToken);
}

/// <summary>Teacher-on-duty rosters and boarding (dormitories, beds per term, exeats).</summary>
public sealed class BoardingService(IEducationRepository store, IEducationUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock) : IBoardingService
{
    public async Task<Result<DutyRosterDto>> CreateRosterAsync(CreateDutyRosterRequest request, CancellationToken cancellationToken)
    {
        if (await One<Term>(t => t.Code == Norm(request.TermCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        var created = DutyRoster.Create(request.Code, request.Name, term, request.StartDate, request.EndDate, request.TeachersPerSlot, request.SlotLength);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var roster = created.Value;
        if (await One<DutyRoster>(r => r.Code == roster.Code, cancellationToken) is not null)
        {
            return EduErrors.Exists("Roster", roster.Code);
        }

        var planned = await PlanAsync(roster, term, roster.StartDate, request.Teachers, request.Away, [], cancellationToken);
        if (planned.IsFailure)
        {
            return planned.Error;
        }

        store.Add(roster);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? await DtoAsync(roster, planned.Value, cancellationToken) : EduErrors.Exists("Roster", roster.Code);
    }

    public async Task<Result<DutyRosterDto>> GetRosterAsync(string code, CancellationToken cancellationToken) =>
        await One<DutyRoster>(r => r.Code == Norm(code), cancellationToken) is { } roster ? await DtoAsync(roster, [], cancellationToken) : EduErrors.NotFound("Roster", code);

    public async Task<Result<DutyRosterDto>> RegenerateAsync(string code, RegenerateRosterRequest request, CancellationToken cancellationToken)
    {
        if (await One<DutyRoster>(r => r.Code == Norm(code), cancellationToken) is not { } roster)
        {
            return EduErrors.NotFound("Roster", code);
        }

        var term = (await One<Term>(t => t.Id == roster.TermId, cancellationToken))!;
        var all = await store.ListAsync<DutyAssignment>(a => a.RosterId == roster.Id, cancellationToken);
        var kept = all.Where(a => a.FromDate < request.FromDate).ToList();
        foreach (var a in all.Except(kept))
        {
            store.Remove(a);
        }

        // Keep the same pool unless a new one is given: the teachers already on this roster.
        var teachers = request.Teachers ?? [.. all.GroupBy(a => a.StaffNo).Select(g => new DutyTeacherInput(g.Key, g.First().TeacherName))];
        var planned = await PlanAsync(roster, term, request.FromDate, teachers, request.Away, kept, cancellationToken);
        if (planned.IsFailure)
        {
            return planned.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(roster, planned.Value, cancellationToken);
    }

    /// <summary>Hands one teacher's duty in the slot covering Date to another teacher (a swap agreed between them).</summary>
    public async Task<Result<DutyRosterDto>> SwapAsync(string code, SwapDutyRequest request, CancellationToken cancellationToken)
    {
        if (await One<DutyRoster>(r => r.Code == Norm(code), cancellationToken) is not { } roster)
        {
            return EduErrors.NotFound("Roster", code);
        }

        var slot = await store.ListAsync<DutyAssignment>(a => a.RosterId == roster.Id && a.FromDate <= request.Date && a.ToDate >= request.Date, cancellationToken);
        var (from, to) = (Norm(request.FromStaffNo), Norm(request.ToStaffNo));
        if (slot.FirstOrDefault(a => a.StaffNo == from) is not { } duty)
        {
            return EduErrors.NotFound("Duty", $"{from} on {request.Date:yyyy-MM-dd}");
        }

        if (slot.Any(a => a.StaffNo == to) || EduErrors.Code(to, 20, "Staff number", out _).IsFailure || EduErrors.Text(request.ToName, 150, "Teacher name").IsFailure)
        {
            return EduErrors.Invalid($"{to} is already on duty in that slot, or the staff number/name is not valid.");
        }

        duty.Swap(to, request.ToName.Trim());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(roster, [], cancellationToken);
    }

    public async Task<IReadOnlyList<OnDutyDto>> OnDutyAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var duties = await store.ListAsync<DutyAssignment>(a => a.FromDate <= date && a.ToDate >= date, cancellationToken);
        var ids = duties.Select(d => d.RosterId).Distinct().ToList();
        var rosters = (await store.ListAsync<DutyRoster>(r => ids.Contains(r.Id), cancellationToken)).ToDictionary(r => r.Id);
        return [.. duties.OrderBy(d => rosters[d.RosterId].Code).ThenBy(d => d.StaffNo)
            .Select(d => new OnDutyDto(rosters[d.RosterId].Code, rosters[d.RosterId].Name, d.FromDate, d.ToDate, d.StaffNo, d.TeacherName))];
    }

    public async Task<IReadOnlyList<DormitoryDto>> ListDormitoriesAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListAsync<Dormitory>(null, cancellationToken)).Where(d => currentUser.CanSeeOrgUnit(d.Campus)).OrderBy(d => d.Code).Select(ToDto)];

    public async Task<Result<DormitoryDto>> CreateDormitoryAsync(CreateDormitoryRequest request, CancellationToken cancellationToken)
    {
        var created = Dormitory.Create(request.Code, request.Name, request.Gender, request.Capacity, request.Campus);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var d = created.Value;
        if (await One<Dormitory>(x => x.Code == d.Code, cancellationToken) is not null)
        {
            return EduErrors.Exists("Dormitory", d.Code);
        }

        store.Add(d);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? ToDto(d) : EduErrors.Exists("Dormitory", d.Code);
    }

    public async Task<Result<DormitoryDto>> ChangeDormitoryAsync(string code, ChangeDormitoryRequest request, CancellationToken cancellationToken)
    {
        if (await One<Dormitory>(x => x.Code == Norm(code), cancellationToken) is not { } d)
        {
            return EduErrors.NotFound("Dormitory", code);
        }

        var changed = d.Change(request.Capacity, request.IsActive);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(d);
    }

    /// <summary>Gives the student a bed for the term (moves them if they already have one). Checks gender, capacity and the bed.</summary>
    public async Task<Result<BoarderDto>> AllocateAsync(AllocateBedRequest request, CancellationToken cancellationToken)
    {
        if (await One<Student>(s => s.AdmissionNo == Norm(request.AdmissionNo), cancellationToken) is not { } student)
        {
            return EduErrors.NotFound("Student", request.AdmissionNo);
        }

        if (student.Status != StudentStatus.Active)
        {
            return EduErrors.StudentInactive(student.AdmissionNo);
        }

        if (await One<Term>(t => t.Code == Norm(request.TermCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        if (await One<Dormitory>(d => d.Code == Norm(request.DormitoryCode), cancellationToken) is not { IsActive: true } dorm || !currentUser.CanSeeOrgUnit(dorm.Campus))
        {
            return EduErrors.NotFound("Dormitory", request.DormitoryCode);
        }

        var existing = await One<BoardingAllocation>(a => a.StudentId == student.Id && a.TermId == term.Id, cancellationToken);
        var placed = await CanPlaceAsync(student, term, dorm, request.BedNo, existing?.Id, cancellationToken);
        if (placed.IsFailure)
        {
            return placed.Error;
        }

        if (existing is not null)
        {
            store.Remove(existing);
        }

        var allocation = new BoardingAllocation(student.Id, term.Id, dorm.Id, request.BedNo);
        store.Add(allocation);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? new BoarderDto(student.AdmissionNo, student.FullName, student.Gender, dorm.Code, dorm.Name, allocation.BedNo)
            : EduErrors.Exists("Bed", $"{dorm.Code} {request.BedNo}");
    }

    /// <summary>Removes the student's bed for the term. Fees already billed are not changed (adjust the invoice in AR).</summary>
    public async Task<Result<bool>> MakeDayScholarAsync(string admissionNo, string termCode, CancellationToken cancellationToken)
    {
        var student = await One<Student>(s => s.AdmissionNo == Norm(admissionNo), cancellationToken);
        var term = await One<Term>(t => t.Code == Norm(termCode), cancellationToken);
        if (student is null || term is null || await One<BoardingAllocation>(a => a.StudentId == student.Id && a.TermId == term.Id, cancellationToken) is not { } allocation)
        {
            return EduErrors.NotFound("Boarding allocation", $"{admissionNo} {termCode}");
        }

        store.Remove(allocation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Copies last term's beds to the new term for active students without one yet. Safe to rerun.</summary>
    public async Task<Result<RollOverDto>> RollOverAsync(RollOverRequest request, CancellationToken cancellationToken)
    {
        var from = await One<Term>(t => t.Code == Norm(request.FromTermCode), cancellationToken);
        var to = await One<Term>(t => t.Code == Norm(request.ToTermCode), cancellationToken);
        if (from is null || to is null)
        {
            return EduErrors.NotFound("Term", from is null ? request.FromTermCode : request.ToTermCode);
        }

        var source = await store.ListAsync<BoardingAllocation>(a => a.TermId == from.Id, cancellationToken);
        var already = (await store.ListAsync<BoardingAllocation>(a => a.TermId == to.Id, cancellationToken)).Select(a => a.StudentId).ToHashSet();
        var ids = source.Select(a => a.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        var dorms = (await store.ListAsync<Dormitory>(null, cancellationToken)).ToDictionary(d => d.Id);
        int copied = 0, skipped = 0;
        var notCopied = new List<string>();
        foreach (var a in source.OrderBy(a => students[a.StudentId].AdmissionNo))
        {
            var student = students[a.StudentId];
            if (already.Contains(student.Id))
            {
                skipped++;
                continue;
            }

            if (student.Status != StudentStatus.Active || !dorms[a.DormitoryId].IsActive
                || (await CanPlaceAsync(student, to, dorms[a.DormitoryId], a.BedNo, null, cancellationToken)).IsFailure)
            {
                notCopied.Add(student.AdmissionNo);
                continue;
            }

            store.Add(new BoardingAllocation(student.Id, to.Id, a.DormitoryId, a.BedNo));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            copied++;
        }

        return new RollOverDto(copied, skipped, notCopied);
    }

    public async Task<Result<IReadOnlyList<BoarderDto>>> ListBoardersAsync(string termCode, string? dormitoryCode, CancellationToken cancellationToken)
    {
        if (await One<Term>(t => t.Code == Norm(termCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var dorms = (await store.ListAsync<Dormitory>(null, cancellationToken))
            .Where(d => currentUser.CanSeeOrgUnit(d.Campus) && (dormitoryCode is null || d.Code == Norm(dormitoryCode))).ToDictionary(d => d.Id);
        var allocations = (await store.ListAsync<BoardingAllocation>(a => a.TermId == term.Id, cancellationToken)).Where(a => dorms.ContainsKey(a.DormitoryId)).ToList();
        var ids = allocations.Select(a => a.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        return Result<IReadOnlyList<BoarderDto>>.Success([.. allocations
            .Select(a => new BoarderDto(students[a.StudentId].AdmissionNo, students[a.StudentId].FullName, students[a.StudentId].Gender, dorms[a.DormitoryId].Code, dorms[a.DormitoryId].Name, a.BedNo))
            .OrderBy(b => b.DormitoryCode).ThenBy(b => b.BedNo).ThenBy(b => b.AdmissionNo)]);
    }

    public async Task<Result<IReadOnlyList<OccupancyDto>>> OccupancyAsync(string termCode, CancellationToken cancellationToken)
    {
        if (await One<Term>(t => t.Code == Norm(termCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", termCode);
        }

        var used = (await store.ListAsync<BoardingAllocation>(a => a.TermId == term.Id, cancellationToken)).GroupBy(a => a.DormitoryId).ToDictionary(g => g.Key, g => g.Count());
        return Result<IReadOnlyList<OccupancyDto>>.Success([.. (await store.ListAsync<Dormitory>(null, cancellationToken))
            .Where(d => currentUser.CanSeeOrgUnit(d.Campus)).OrderBy(d => d.Code)
            .Select(d => new OccupancyDto(d.Code, d.Name, d.Gender, d.Capacity, used.GetValueOrDefault(d.Id), d.Capacity - used.GetValueOrDefault(d.Id)))]);
    }

    /// <summary>A boarder leaves on exeat now (only one open exeat at a time).</summary>
    public async Task<Result<ExeatDto>> SendOutAsync(CreateExeatRequest request, CancellationToken cancellationToken)
    {
        if (await One<Student>(s => s.AdmissionNo == Norm(request.AdmissionNo), cancellationToken) is not { Status: StudentStatus.Active } student)
        {
            return EduErrors.NotFound("Student", request.AdmissionNo);
        }

        var today = clock.Today;
        var terms = (await store.ListAsync<Term>(t => t.StartDate <= today && t.EndDate >= today, cancellationToken)).Select(t => t.Id).ToList();
        if (await One<BoardingAllocation>(a => a.StudentId == student.Id && terms.Contains(a.TermId), cancellationToken) is null)
        {
            return EduErrors.Invalid($"{student.AdmissionNo} is not a boarder this term.");
        }

        if (await One<Exeat>(e => e.StudentId == student.Id && e.ReturnedAt == null, cancellationToken) is not null)
        {
            return EduErrors.Invalid($"{student.AdmissionNo} is already out on exeat.");
        }

        var created = Exeat.Create(student.Id, clock.UtcNow, request.ExpectedBack, request.Reason, request.CollectedBy);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(created.Value, student);
    }

    public async Task<Result<ExeatDto>> ReturnAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await One<Exeat>(e => e.Id == id, cancellationToken) is not { } exeat)
        {
            return EduErrors.NotFound("Exeat", id.ToString());
        }

        var back = exeat.Return(clock.UtcNow);
        if (back.IsFailure)
        {
            return back.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(exeat, (await One<Student>(s => s.Id == exeat.StudentId, cancellationToken))!);
    }

    /// <summary>Boarders out on exeat now; Overdue = past their expected return.</summary>
    public async Task<IReadOnlyList<ExeatDto>> OutNowAsync(CancellationToken cancellationToken)
    {
        var open = await store.ListAsync<Exeat>(e => e.ReturnedAt == null, cancellationToken);
        var ids = open.Select(e => e.StudentId).ToList();
        var students = (await store.ListAsync<Student>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
        return [.. open.OrderBy(e => e.ExpectedBack).Select(e => ToDto(e, students[e.StudentId]))];
    }

    private async Task<Result<List<DutyAssignment>>> PlanAsync(
        DutyRoster roster, Term term, DateOnly from, IReadOnlyList<DutyTeacherInput>? teachers, IReadOnlyList<AwayInput>? away, IReadOnlyList<DutyAssignment> kept, CancellationToken ct)
    {
        var pool = teachers is { Count: > 0 }
            ? teachers.Select(t => new DutyPlanner.Teacher(Norm(t.StaffNo), t.Name?.Trim() ?? string.Empty)).ToList()
            : [.. (await store.ListAsync<TeachingAssignment>(a => a.Year == term.Year, ct)).GroupBy(a => a.StaffNo).OrderBy(g => g.Key).Select(g => new DutyPlanner.Teacher(g.Key, g.First().TeacherName))];
        if (pool.Count < roster.TeachersPerSlot || pool.Any(t => EduErrors.Code(t.StaffNo, 20, "Staff number", out _).IsFailure || EduErrors.Text(t.Name, 150, "Teacher name").IsFailure)
            || pool.Select(t => t.StaffNo).Distinct().Count() != pool.Count)
        {
            return EduErrors.Invalid($"Need at least {roster.TeachersPerSlot} different teachers (staff number and name) for the roster.");
        }

        var awayList = (away ?? []).Select(a => new DutyPlanner.Away(Norm(a.StaffNo), a.From, a.To)).ToList();
        var prior = kept.GroupBy(a => a.StaffNo).ToDictionary(g => g.Key, g => g.Count());
        var (plan, _) = DutyPlanner.Plan([.. roster.Slots(from)], pool, roster.TeachersPerSlot, awayList, prior);
        var added = new List<DutyAssignment>();
        foreach (var (slotFrom, slotTo, picks) in plan)
        {
            foreach (var t in picks)
            {
                var a = new DutyAssignment(roster.Id, slotFrom, slotTo, t.StaffNo, t.Name);
                store.Add(a);
                added.Add(a);
            }
        }

        return added;
    }

    private async Task<Result> CanPlaceAsync(Student student, Term term, Dormitory dorm, string? bedNo, Guid? replacing, CancellationToken ct)
    {
        if (dorm.Gender is not null && student.Gender is not null && dorm.Gender != student.Gender)
        {
            return EduErrors.Invalid($"{dorm.Name} is for gender {dorm.Gender}.");
        }

        var inDorm = (await store.ListAsync<BoardingAllocation>(a => a.TermId == term.Id && a.DormitoryId == dorm.Id, ct)).Where(a => a.Id != replacing).ToList();
        if (inDorm.Count >= dorm.Capacity)
        {
            return EduErrors.Invalid($"{dorm.Name} is full ({dorm.Capacity} beds).");
        }

        var bed = string.IsNullOrWhiteSpace(bedNo) ? null : bedNo.Trim().ToUpperInvariant();
        return bed is not null && (bed.Length > 10 || inDorm.Any(a => a.BedNo == bed))
            ? EduErrors.Invalid($"Bed {bed} in {dorm.Name} is taken (or longer than 10 characters).")
            : Result.Success();
    }

    private async Task<DutyRosterDto> DtoAsync(DutyRoster roster, IReadOnlyList<DutyAssignment> unsaved, CancellationToken ct)
    {
        var term = (await One<Term>(t => t.Id == roster.TermId, ct))!;
        var rows = (await store.ListAsync<DutyAssignment>(a => a.RosterId == roster.Id, ct)).Union(unsaved).ToList();
        var slots = rows.GroupBy(a => (a.FromDate, a.ToDate)).OrderBy(g => g.Key.FromDate)
            .Select(g => new DutySlotDto(g.Key.FromDate, g.Key.ToDate, [.. g.OrderBy(a => a.StaffNo).Select(a => new DutyTeacherInput(a.StaffNo, a.TeacherName))])).ToList();
        return new DutyRosterDto(roster.Code, roster.Name, term.Code, roster.StartDate, roster.EndDate, roster.TeachersPerSlot, roster.SlotLength, slots,
            [.. slots.Where(s => s.Teachers.Count < roster.TeachersPerSlot).Select(s => s.From)]);
    }

    private async Task<T?> One<T>(System.Linq.Expressions.Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity => (await store.ListAsync(where, ct)).FirstOrDefault();

    private static string Norm(string? code) => SchoolService.Norm(code);

    private static DormitoryDto ToDto(Dormitory d) => new(d.Id, d.Code, d.Name, d.Gender, d.Capacity, d.Campus, d.IsActive);

    private ExeatDto ToDto(Exeat e, Student s) =>
        new(e.Id, s.AdmissionNo, s.FullName, e.LeftAt, e.ExpectedBack, e.Reason, e.CollectedBy, e.ReturnedAt, e.ReturnedAt is null && e.ExpectedBack < clock.UtcNow);
}
