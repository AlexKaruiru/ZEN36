using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Education.Domain;

/// <summary>A dormitory (or hostel) with a bed capacity; Gender M/F limits who can be placed there.</summary>
public sealed class Dormitory : AuditableEntity
{
    private Dormitory() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Gender { get; private set; }

    public int Capacity { get; private set; }

    public string? Campus { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<Dormitory> Create(string code, string name, string? gender, int capacity, string? campus)
    {
        if (EduErrors.Code(code, 20, "Dormitory code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var g = string.IsNullOrWhiteSpace(gender) ? null : gender.Trim().ToUpperInvariant();
        if (EduErrors.Text(name, 100, "Dormitory name").IsFailure || g is not (null or "M" or "F"))
        {
            return EduErrors.Invalid("Dormitory: a name and gender M, F or none.");
        }

        var d = new Dormitory { Code = c, Name = name.Trim(), Gender = g, Campus = string.IsNullOrWhiteSpace(campus) ? null : campus.Trim().ToUpperInvariant() };
        var set = d.Change(capacity, true);
        return set.IsFailure ? set.Error : d;
    }

    public Result Change(int capacity, bool active)
    {
        if (capacity is < 1 or > 2000)
        {
            return EduErrors.Invalid("Capacity 1-2000 beds.");
        }

        (Capacity, IsActive) = (capacity, active);
        return Result.Success();
    }
}

/// <summary>A boarder's bed for a term. A student with no allocation in a term is a day scholar that term.</summary>
public sealed class BoardingAllocation : AuditableEntity
{
    private BoardingAllocation() { } // EF Core

    public BoardingAllocation(Guid studentId, Guid termId, Guid dormitoryId, string? bedNo) =>
        (StudentId, TermId, DormitoryId, BedNo) = (studentId, termId, dormitoryId, string.IsNullOrWhiteSpace(bedNo) ? null : bedNo.Trim().ToUpperInvariant());

    public Guid StudentId { get; private set; }

    public Guid TermId { get; private set; }

    public Guid DormitoryId { get; private set; }

    public string? BedNo { get; private set; }
}

/// <summary>Leave-out of a boarder (exeat): out now, expected back by a time, return recorded at the gate.</summary>
public sealed class Exeat : AuditableEntity
{
    private Exeat() { } // EF Core

    public Guid StudentId { get; private set; }

    public DateTimeOffset LeftAt { get; private set; }

    public DateTimeOffset ExpectedBack { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? CollectedBy { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }

    public static Result<Exeat> Create(Guid studentId, DateTimeOffset leftAt, DateTimeOffset expectedBack, string reason, string? collectedBy)
    {
        if (expectedBack <= leftAt || EduErrors.Text(reason, 200, "Reason").IsFailure || collectedBy?.Length > 150)
        {
            return EduErrors.Invalid("Exeat: a reason (200), collected by (150) and an expected return after leaving.");
        }

        return new Exeat { StudentId = studentId, LeftAt = leftAt, ExpectedBack = expectedBack, Reason = reason.Trim(), CollectedBy = string.IsNullOrWhiteSpace(collectedBy) ? null : collectedBy.Trim() };
    }

    public Result Return(DateTimeOffset at)
    {
        if (ReturnedAt is not null || at < LeftAt)
        {
            return EduErrors.Invalid("Already back, or the return is before leaving.");
        }

        ReturnedAt = at;
        return Result.Success();
    }
}

public enum DutySlotLength
{
    Day,
    Week,
}

/// <summary>
/// Teacher-on-duty roster for a term: TeachersPerSlot teachers (2, 4, ... by school size) per school day or per week,
/// rotated fairly (fewest duties first) and skipping teachers who are away.
/// </summary>
public sealed class DutyRoster : AuditableEntity
{
    private DutyRoster() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Guid TermId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public int TeachersPerSlot { get; private set; }

    public DutySlotLength SlotLength { get; private set; }

    public static Result<DutyRoster> Create(string code, string name, Term term, DateOnly? start, DateOnly? end, int teachersPerSlot, DutySlotLength slotLength)
    {
        if (EduErrors.Code(code, 30, "Roster code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var (from, to) = (start ?? term.StartDate, end ?? term.EndDate);
        if (EduErrors.Text(name, 100, "Roster name").IsFailure || teachersPerSlot is < 1 or > 20 || from > to || from < term.StartDate || to > term.EndDate)
        {
            return EduErrors.Invalid("Roster: a name, 1-20 teachers per slot and dates inside the term.");
        }

        return new DutyRoster { Code = c, Name = name.Trim(), TermId = term.Id, StartDate = from, EndDate = to, TeachersPerSlot = teachersPerSlot, SlotLength = slotLength };
    }

    /// <summary>The slots from <paramref name="from"/>: each school day (Mon-Fri), or each week (Monday to Sunday, clipped to the roster).</summary>
    public IEnumerable<(DateOnly From, DateOnly To)> Slots(DateOnly from)
    {
        for (var d = from < StartDate ? StartDate : from; d <= EndDate; d = d.AddDays(1))
        {
            if (SlotLength == DutySlotLength.Day)
            {
                if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                {
                    yield return (d, d);
                }

                continue;
            }

            var sunday = d.AddDays((7 - (int)d.DayOfWeek) % 7);
            yield return (d, sunday < EndDate ? sunday : EndDate);
            d = sunday;
        }
    }
}

/// <summary>One teacher on duty for one slot of a roster.</summary>
public sealed class DutyAssignment : Entity
{
    private DutyAssignment() { } // EF Core

    public DutyAssignment(Guid rosterId, DateOnly from, DateOnly to, string staffNo, string teacherName) =>
        (RosterId, FromDate, ToDate, StaffNo, TeacherName) = (rosterId, from, to, staffNo, teacherName);

    public Guid RosterId { get; private set; }

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    public string StaffNo { get; private set; } = string.Empty;

    public string TeacherName { get; private set; } = string.Empty;

    public void Swap(string staffNo, string teacherName) => (StaffNo, TeacherName) = (staffNo, teacherName);
}

/// <summary>Fair rotation: each slot takes the available teachers with the fewest duties so far, in pool order on ties.</summary>
public static class DutyPlanner
{
    public sealed record Teacher(string StaffNo, string Name);

    public sealed record Away(string StaffNo, DateOnly From, DateOnly To);

    /// <summary>Returns the picks per slot, plus the slots that could not be filled in full.</summary>
    public static (List<(DateOnly From, DateOnly To, List<Teacher> Teachers)> Plan, List<DateOnly> Short) Plan(
        IReadOnlyList<(DateOnly From, DateOnly To)> slots, IReadOnlyList<Teacher> pool, int perSlot, IReadOnlyList<Away> away, IReadOnlyDictionary<string, int> priorDuties)
    {
        var counts = pool.ToDictionary(t => t.StaffNo, t => priorDuties.GetValueOrDefault(t.StaffNo));
        var order = pool.Select((t, i) => (t.StaffNo, i)).ToDictionary(x => x.StaffNo, x => x.i);
        var plan = new List<(DateOnly, DateOnly, List<Teacher>)>();
        var shortSlots = new List<DateOnly>();
        foreach (var (from, to) in slots)
        {
            var picks = pool.Where(t => !away.Any(a => a.StaffNo == t.StaffNo && a.From <= to && a.To >= from))
                .OrderBy(t => counts[t.StaffNo]).ThenBy(t => order[t.StaffNo]).Take(perSlot).ToList();
            foreach (var t in picks)
            {
                counts[t.StaffNo]++;
            }

            if (picks.Count < perSlot)
            {
                shortSlots.Add(from);
            }

            plan.Add((from, to, picks));
        }

        return (plan, shortSlots);
    }
}
