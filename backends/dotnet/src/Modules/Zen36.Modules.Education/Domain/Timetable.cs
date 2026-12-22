using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Education.Domain;

/// <summary>
/// A weekly class timetable for a term: DaysPerWeek x PeriodsPerDay teaching slots. Lessons per subject per stream come
/// from the requirements; teachers from the year's teaching assignments. Publishing marks it as the one in use.
/// </summary>
public sealed class Timetable : AuditableEntity
{
    private Timetable() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Guid TermId { get; private set; }

    public int Year { get; private set; }

    public int DaysPerWeek { get; private set; }

    public int PeriodsPerDay { get; private set; }

    /// <summary>Most lessons of one subject a stream has in a day (spreads subjects over the week).</summary>
    public int MaxSubjectPerDay { get; private set; }

    /// <summary>Most lessons a teacher teaches in a day; 0 = no limit.</summary>
    public int TeacherMaxPerDay { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public static Result<Timetable> Create(string code, string name, Term term, int daysPerWeek, int periodsPerDay, int maxSubjectPerDay, int teacherMaxPerDay)
    {
        if (EduErrors.Code(code, 30, "Timetable code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var t = new Timetable { Code = c, TermId = term.Id, Year = term.Year };
        var set = t.Configure(name, daysPerWeek, periodsPerDay, maxSubjectPerDay, teacherMaxPerDay);
        return set.IsFailure ? set.Error : t;
    }

    public Result Configure(string name, int daysPerWeek, int periodsPerDay, int maxSubjectPerDay, int teacherMaxPerDay)
    {
        if (EduErrors.Text(name, 100, "Timetable name").IsFailure || daysPerWeek is < 1 or > 6 || periodsPerDay is < 1 or > 14
            || maxSubjectPerDay is < 1 or > 14 || teacherMaxPerDay is < 0 or > 14)
        {
            return EduErrors.Invalid("Timetable: a name, 1-6 days, 1-14 periods a day, 1-14 lessons of a subject a day, teacher limit 0-14 a day.");
        }

        (Name, DaysPerWeek, PeriodsPerDay, MaxSubjectPerDay, TeacherMaxPerDay) = (name.Trim(), daysPerWeek, periodsPerDay, maxSubjectPerDay, teacherMaxPerDay);
        return Result.Success();
    }

    public void Publish(DateTimeOffset at) => PublishedAt = at;

    /// <summary>Day 1 = Monday.</summary>
    public static int DayOf(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
}

/// <summary>How many lessons a week a stream has of a subject.</summary>
public sealed class TimetableRequirement : Entity
{
    private TimetableRequirement() { } // EF Core

    public TimetableRequirement(Guid timetableId, Guid streamId, Guid subjectId, int lessonsPerWeek) =>
        (TimetableId, StreamId, SubjectId, LessonsPerWeek) = (timetableId, streamId, subjectId, lessonsPerWeek);

    public Guid TimetableId { get; private set; }

    public Guid StreamId { get; private set; }

    public Guid SubjectId { get; private set; }

    public int LessonsPerWeek { get; private set; }
}

/// <summary>A teacher who cannot teach on a day (Period null = all day), e.g. a part-timer or a standing commitment.</summary>
public sealed class TeacherUnavailability : Entity
{
    private TeacherUnavailability() { } // EF Core

    public TeacherUnavailability(Guid timetableId, string staffNo, int day, int? period) => (TimetableId, StaffNo, Day, Period) = (timetableId, staffNo, day, period);

    public Guid TimetableId { get; private set; }

    public string StaffNo { get; private set; } = string.Empty;

    public int Day { get; private set; }

    public int? Period { get; private set; }
}

public sealed class TimetableLesson : Entity
{
    private TimetableLesson() { } // EF Core

    public TimetableLesson(Guid timetableId, int day, int period, Guid streamId, Guid subjectId, string staffNo, string teacherName) =>
        (TimetableId, Day, Period, StreamId, SubjectId, StaffNo, TeacherName) = (timetableId, day, period, streamId, subjectId, staffNo, teacherName);

    public Guid TimetableId { get; private set; }

    public int Day { get; private set; }

    public int Period { get; private set; }

    public Guid StreamId { get; private set; }

    public Guid SubjectId { get; private set; }

    public string StaffNo { get; private set; } = string.Empty;

    public string TeacherName { get; private set; } = string.Empty;

    public void MoveTo(int day, int period) => (Day, Period) = (day, period);
}

/// <summary>Cover for one lesson on one date while its teacher is away. CoverStaffNo null = nobody free (supervise / merge).</summary>
public sealed class LessonCover : Entity
{
    private LessonCover() { } // EF Core

    public LessonCover(Guid timetableId, DateOnly date, int period, Guid streamId, Guid subjectId, string absentStaffNo, string? coverStaffNo, string? coverName) =>
        (TimetableId, Date, Period, StreamId, SubjectId, AbsentStaffNo, CoverStaffNo, CoverName) = (timetableId, date, period, streamId, subjectId, absentStaffNo, coverStaffNo, coverName);

    public Guid TimetableId { get; private set; }

    public DateOnly Date { get; private set; }

    public int Period { get; private set; }

    public Guid StreamId { get; private set; }

    public Guid SubjectId { get; private set; }

    public string AbsentStaffNo { get; private set; } = string.Empty;

    public string? CoverStaffNo { get; private set; }

    public string? CoverName { get; private set; }
}

/// <summary>
/// Builds a clash-free week: a stream and a teacher are in one lesson per slot at most; no slot where the teacher is
/// unavailable; at most MaxSubjectPerDay lessons of a subject per stream per day and TeacherMaxPerDay per teacher per day.
/// Hardest lessons first (busiest teachers and streams), each into the slot that keeps subjects and teachers spread; one
/// level of repair (move a blocking lesson elsewhere), and seeded restarts keeping the best week. Same seed, same result.
/// </summary>
public static class TimetableGenerator
{
    public sealed record Lesson(Guid StreamId, Guid SubjectId, string StaffNo);

    public sealed record Settings(int Days, int Periods, int MaxSubjectPerDay, int TeacherMaxPerDay, IReadOnlySet<(string StaffNo, int Day, int? Period)> Unavailable);

    public sealed record Placed(Lesson Lesson, int Day, int Period);

    /// <summary><paramref name="fixedLessons"/> (placed by hand) stay where they are; only <paramref name="lessons"/> are placed around them.</summary>
    public static (List<Placed> Placed, List<Lesson> Unplaced) Generate(
        IReadOnlyList<Lesson> lessons, Settings settings, int seed = 1, int attempts = 40, IReadOnlyList<Placed>? fixedLessons = null)
    {
        (List<Placed>, List<Lesson>) best = ([], [.. lessons]);
        var random = new Random(seed);
        for (var attempt = 0; attempt < attempts && best.Item2.Count > 0; attempt++)
        {
            var result = new Week(settings, fixedLessons ?? []).Fill(Order(lessons, attempt == 0 ? null : random));
            if (result.Unplaced.Count < best.Item2.Count)
            {
                best = (result.Placed, result.Unplaced);
            }
        }

        return best;
    }

    /// <summary>Checks one lesson against the others: returns null when it may sit at (day, period).</summary>
    public static string? Clash(Placed candidate, IEnumerable<Placed> others, Settings settings)
    {
        var rest = others.ToList();
        var (l, d, p) = (candidate.Lesson, candidate.Day, candidate.Period);
        if (d < 1 || d > settings.Days || p < 1 || p > settings.Periods)
        {
            return "outside the week";
        }

        if (rest.Any(o => o.Day == d && o.Period == p && o.Lesson.StreamId == l.StreamId))
        {
            return "the stream already has a lesson then";
        }

        if (rest.Any(o => o.Day == d && o.Period == p && o.Lesson.StaffNo == l.StaffNo))
        {
            return $"{l.StaffNo} already teaches then";
        }

        if (settings.Unavailable.Contains((l.StaffNo, d, null)) || settings.Unavailable.Contains((l.StaffNo, d, p)))
        {
            return $"{l.StaffNo} is not available then";
        }

        if (rest.Count(o => o.Day == d && o.Lesson.StreamId == l.StreamId && o.Lesson.SubjectId == l.SubjectId) >= settings.MaxSubjectPerDay)
        {
            return "the subject is already at its daily limit";
        }

        return settings.TeacherMaxPerDay > 0 && rest.Count(o => o.Day == d && o.Lesson.StaffNo == l.StaffNo) >= settings.TeacherMaxPerDay
            ? $"{l.StaffNo} is at the daily limit"
            : null;
    }

    private static List<Lesson> Order(IReadOnlyList<Lesson> lessons, Random? random)
    {
        var teacherLoad = lessons.GroupBy(l => l.StaffNo).ToDictionary(g => g.Key, g => g.Count());
        var streamLoad = lessons.GroupBy(l => l.StreamId).ToDictionary(g => g.Key, g => g.Count());
        var noise = lessons.Select(_ => random?.Next(1000) ?? 0).ToList();
        return [.. lessons.Select((l, i) => (l, i))
            .OrderByDescending(x => teacherLoad[x.l.StaffNo] + streamLoad[x.l.StreamId] + (random is null ? 0 : noise[x.i] % 7))
            .ThenBy(x => noise[x.i]).ThenBy(x => x.i).Select(x => x.l)];
    }

    private sealed class Week
    {
        private readonly Settings s;
        private readonly HashSet<(int, int, Guid)> pinned = [];

        public Week(Settings settings, IReadOnlyList<Placed> fixedLessons)
        {
            s = settings;
            foreach (var f in fixedLessons)
            {
                Put(f.Lesson, f.Day, f.Period);
                pinned.Add((f.Day, f.Period, f.Lesson.StreamId));
            }
        }

        private readonly Dictionary<(int, int, Guid), Lesson> byStream = [];
        private readonly Dictionary<(int, int, string), Lesson> byTeacher = [];
        private readonly Dictionary<(int, Guid, Guid), int> subjectDay = [];
        private readonly Dictionary<(int, string), int> teacherDay = [];

        public (List<Placed> Placed, List<Lesson> Unplaced) Fill(List<Lesson> lessons)
        {
            var unplaced = new List<Lesson>();
            foreach (var lesson in lessons)
            {
                if (Best(lesson) is { } slot)
                {
                    Put(lesson, slot.Day, slot.Period);
                }
                else if (!Repair(lesson))
                {
                    unplaced.Add(lesson);
                }
            }

            return ([.. byStream.Where(x => !pinned.Contains(x.Key)).Select(x => new Placed(x.Value, x.Key.Item1, x.Key.Item2))], unplaced);
        }

        private (int Day, int Period)? Best(Lesson l)
        {
            (int, int)? best = null;
            var bestScore = int.MaxValue;
            for (var d = 1; d <= s.Days; d++)
            {
                for (var p = 1; p <= s.Periods; p++)
                {
                    if (!Fits(l, d, p))
                    {
                        continue;
                    }

                    // Spread: fewest of this subject that day, then the teacher's lightest day, then earlier periods.
                    var score = (subjectDay.GetValueOrDefault((d, l.StreamId, l.SubjectId)) * 100) + (teacherDay.GetValueOrDefault((d, l.StaffNo)) * 10) + p;
                    if (score < bestScore)
                    {
                        (best, bestScore) = ((d, p), score);
                    }
                }
            }

            return best;
        }

        private bool Fits(Lesson l, int d, int p) =>
            !byStream.ContainsKey((d, p, l.StreamId)) && !byTeacher.ContainsKey((d, p, l.StaffNo))
            && !s.Unavailable.Contains((l.StaffNo, d, null)) && !s.Unavailable.Contains((l.StaffNo, d, p))
            && subjectDay.GetValueOrDefault((d, l.StreamId, l.SubjectId)) < s.MaxSubjectPerDay
            && (s.TeacherMaxPerDay == 0 || teacherDay.GetValueOrDefault((d, l.StaffNo)) < s.TeacherMaxPerDay);

        /// <summary>Frees a slot by moving the one lesson blocking it (same stream or same teacher) to another slot.</summary>
        private bool Repair(Lesson l)
        {
            for (var d = 1; d <= s.Days; d++)
            {
                for (var p = 1; p <= s.Periods; p++)
                {
                    var blockers = new[] { byStream.GetValueOrDefault((d, p, l.StreamId)), byTeacher.GetValueOrDefault((d, p, l.StaffNo)) }.Where(b => b is not null).Distinct().ToList();
                    if (blockers.Count != 1)
                    {
                        continue;
                    }

                    var blocker = blockers[0]!;
                    if (pinned.Contains((d, p, blocker.StreamId)))
                    {
                        continue; // never move a lesson placed by hand
                    }

                    Take(blocker, d, p);
                    if (Fits(l, d, p))
                    {
                        Put(l, d, p);
                        if (Best(blocker) is { } elsewhere)
                        {
                            Put(blocker, elsewhere.Day, elsewhere.Period);
                            return true;
                        }

                        Take(l, d, p);
                    }

                    Put(blocker, d, p);
                }
            }

            return false;
        }

        private void Put(Lesson l, int d, int p)
        {
            byStream[(d, p, l.StreamId)] = l;
            byTeacher[(d, p, l.StaffNo)] = l;
            subjectDay[(d, l.StreamId, l.SubjectId)] = subjectDay.GetValueOrDefault((d, l.StreamId, l.SubjectId)) + 1;
            teacherDay[(d, l.StaffNo)] = teacherDay.GetValueOrDefault((d, l.StaffNo)) + 1;
        }

        private void Take(Lesson l, int d, int p)
        {
            byStream.Remove((d, p, l.StreamId));
            byTeacher.Remove((d, p, l.StaffNo));
            subjectDay[(d, l.StreamId, l.SubjectId)]--;
            teacherDay[(d, l.StaffNo)]--;
        }
    }
}
