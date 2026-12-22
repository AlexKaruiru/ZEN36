using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Education.Application;

public sealed record RequirementInput(string StreamCode, string SubjectCode, int LessonsPerWeek);

/// <summary>Day 1 = Monday; Period null = the whole day.</summary>
public sealed record UnavailableInput(string StaffNo, int Day, int? Period);

public sealed record CreateTimetableRequest(
    string Code, string Name, string TermCode, int DaysPerWeek, int PeriodsPerDay, int MaxSubjectPerDay, int TeacherMaxPerDay,
    IReadOnlyList<RequirementInput>? Requirements, IReadOnlyList<UnavailableInput>? Unavailable, bool AutoGenerate = true);

/// <summary>KeepExisting: lessons already in the timetable (e.g. placed by hand) stay; only the missing ones are added.</summary>
public sealed record GenerateTimetableRequest(int? Seed, bool KeepExisting = false);

/// <summary>StaffNo null = the teacher assigned to the subject in that stream for the year.</summary>
public sealed record AddLessonRequest(string StreamCode, string SubjectCode, int Day, int Period, string? StaffNo);

public sealed record MoveLessonRequest(string StreamCode, int Day, int Period, int ToDay, int ToPeriod);

public sealed record CoverRequest(string StaffNo, DateOnly From, DateOnly To);

public sealed record LessonDto(int Day, int Period, string StreamCode, string SubjectCode, string StaffNo, string TeacherName);

public sealed record UnplacedDto(string StreamCode, string SubjectCode, string StaffNo, int Lessons);

public sealed record TimetableDto(
    string Code, string Name, string TermCode, int DaysPerWeek, int PeriodsPerDay, int MaxSubjectPerDay, int TeacherMaxPerDay, bool Published,
    IReadOnlyList<RequirementInput> Requirements, IReadOnlyList<UnavailableInput> Unavailable, IReadOnlyList<LessonDto> Lessons, IReadOnlyList<UnplacedDto> Unplaced);

/// <summary>A filtered view: by stream, grade, subject department, teacher or one slot (day + period).</summary>
public sealed record TimetableFilter(string? Stream = null, string? Grade = null, string? Department = null, string? StaffNo = null, int? Day = null, int? Period = null);

/// <summary>A teacher's own week, and for a date: the cover lessons they take and their own lessons others cover.</summary>
public sealed record MyTimetableDto(string TimetableCode, string StaffNo, string TeacherName, IReadOnlyList<LessonDto> Lessons, DateOnly? Date,
    IReadOnlyList<CoverDto> Covering, IReadOnlyList<CoverDto> CoveredForMe);

public sealed record CoverDto(DateOnly Date, int Period, string StreamCode, string SubjectCode, string AbsentStaffNo, string? CoverStaffNo, string? CoverName);

public interface ITimetableService
{
    Task<Result<TimetableDto>> CreateAsync(CreateTimetableRequest request, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> GetAsync(string code, TimetableFilter filter, CancellationToken cancellationToken);

    Task<Result<MyTimetableDto>> MineAsync(string code, DateOnly? date, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> GenerateAsync(string code, GenerateTimetableRequest request, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> MoveAsync(string code, MoveLessonRequest request, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> AddLessonAsync(string code, AddLessonRequest request, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> RemoveLessonAsync(string code, string streamCode, int day, int period, CancellationToken cancellationToken);

    Task<Result<TimetableDto>> PublishAsync(string code, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<CoverDto>>> PlanCoverAsync(string code, CoverRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<CoverDto>>> CoversAsync(string code, DateOnly date, CancellationToken cancellationToken);
}

/// <summary>Class timetables: requirements, generation without clashes, manual moves with clash checks, cover for teachers away.</summary>
public sealed class TimetableService(IEducationRepository store, IEducationUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock) : ITimetableService
{
    public const string ManageTimetables = "edu.timetable.manage";

    /// <summary>
    /// Saves the settings, lesson requirements and teacher unavailability; then generates the first week, or (AutoGenerate
    /// false) leaves it empty for building by hand. Requirements may be empty when building by hand.
    /// </summary>
    public async Task<Result<TimetableDto>> CreateAsync(CreateTimetableRequest request, CancellationToken cancellationToken)
    {
        if (await One<Term>(t => t.Code == Norm(request.TermCode), cancellationToken) is not { } term)
        {
            return EduErrors.NotFound("Term", request.TermCode);
        }

        var created = Timetable.Create(request.Code, request.Name, term, request.DaysPerWeek, request.PeriodsPerDay, request.MaxSubjectPerDay, request.TeacherMaxPerDay);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var tt = created.Value;
        if (await One<Timetable>(x => x.Code == tt.Code, cancellationToken) is not null)
        {
            return EduErrors.Exists("Timetable", tt.Code);
        }

        var streams = (await store.ListAsync<ClassStream>(null, cancellationToken)).ToDictionary(s => s.Code);
        var subjects = (await store.ListAsync<Subject>(null, cancellationToken)).ToDictionary(s => s.Code);
        var teachers = await store.ListAsync<TeachingAssignment>(a => a.Year == tt.Year, cancellationToken);
        var problems = new List<string>();
        var requirements = new List<TimetableRequirement>();
        foreach (var r in request.Requirements ?? [])
        {
            if (!streams.TryGetValue(Norm(r.StreamCode), out var stream) || !subjects.TryGetValue(Norm(r.SubjectCode), out var subject))
            {
                problems.Add($"{r.StreamCode}/{r.SubjectCode}: unknown stream or subject");
            }
            else if (r.LessonsPerWeek is < 1 or > 40 || requirements.Any(x => x.StreamId == stream.Id && x.SubjectId == subject.Id))
            {
                problems.Add($"{stream.Code}/{subject.Code}: 1-40 lessons a week, once per stream and subject");
            }
            else if (!teachers.Any(a => a.StreamId == stream.Id && a.SubjectId == subject.Id))
            {
                problems.Add($"{stream.Code}/{subject.Code}: no teacher assigned for {tt.Year}");
            }
            else
            {
                requirements.Add(new TimetableRequirement(tt.Id, stream.Id, subject.Id, r.LessonsPerWeek));
            }
        }

        var slots = tt.DaysPerWeek * tt.PeriodsPerDay;
        problems.AddRange(requirements.GroupBy(r => r.StreamId).Where(g => g.Sum(r => r.LessonsPerWeek) > slots)
            .Select(g => $"{streams.Values.First(s => s.Id == g.Key).Code}: {g.Sum(r => r.LessonsPerWeek)} lessons do not fit in {slots} periods"));
        var unavailable = (request.Unavailable ?? []).Select(u => new TeacherUnavailability(tt.Id, Norm(u.StaffNo), u.Day, u.Period)).ToList();
        if (unavailable.Any(u => u.Day < 1 || u.Day > tt.DaysPerWeek || u.Period < 1 || u.Period > tt.PeriodsPerDay))
        {
            problems.Add("Unavailable times must be inside the week");
        }

        if ((requirements.Count == 0 && request.AutoGenerate) || problems.Count > 0)
        {
            return EduErrors.Invalid(problems.Count > 0 ? string.Join("; ", problems) : "At least one lesson requirement.");
        }

        store.Add(tt);
        requirements.ForEach(store.Add);
        unavailable.ForEach(store.Add);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return EduErrors.Exists("Timetable", tt.Code);
        }

        return request.AutoGenerate ? await GenerateAsync(tt.Code, new(null), cancellationToken) : await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    /// <summary>Drafts are seen only by timetable managers; everyone else sees a timetable once it is published.</summary>
    public async Task<Result<TimetableDto>> GetAsync(string code, TimetableFilter filter, CancellationToken cancellationToken)
    {
        var tt = await VisibleAsync(code, cancellationToken);
        return tt.IsSuccess ? await DtoAsync(tt.Value, filter, cancellationToken) : tt.Error;
    }

    /// <summary>The signed-in teacher's week (matched by the sign-in on their teaching assignments), plus cover for a date.</summary>
    public async Task<Result<MyTimetableDto>> MineAsync(string code, DateOnly? date, CancellationToken cancellationToken)
    {
        var visible = await VisibleAsync(code, cancellationToken);
        if (visible.IsFailure)
        {
            return visible.Error;
        }

        var tt = visible.Value;
        var me = (currentUser.UserName ?? string.Empty).Trim().ToLowerInvariant();
        if (me.Length == 0 || await One<TeachingAssignment>(a => a.Year == tt.Year && a.UserName == me, cancellationToken) is not { } mine)
        {
            return EduErrors.NotFound("Teacher", $"with sign-in '{currentUser.UserName}' in {tt.Year}");
        }

        var week = await DtoAsync(tt, new TimetableFilter(StaffNo: mine.StaffNo), cancellationToken);
        IReadOnlyList<CoverDto> covering = [], coveredForMe = [];
        if (date is { } d)
        {
            var covers = (await CoversAsync(tt.Code, d, cancellationToken)).Value;
            (covering, coveredForMe) = ([.. covers.Where(c => c.CoverStaffNo == mine.StaffNo)], [.. covers.Where(c => c.AbsentStaffNo == mine.StaffNo)]);
        }

        return new MyTimetableDto(tt.Code, mine.StaffNo, mine.TeacherName, week.Lessons, date, covering, coveredForMe);
    }

    /// <summary>Replaces every lesson with a fresh week (another seed gives another valid arrangement).</summary>
    public async Task<Result<TimetableDto>> GenerateAsync(string code, GenerateTimetableRequest request, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        if (tt.PublishedAt is not null)
        {
            return Error.Rule("edu.timetable_published", $"Timetable {tt.Code} is published: move lessons by hand, or create a new timetable.");
        }

        var requirements = await store.ListAsync<TimetableRequirement>(r => r.TimetableId == tt.Id, cancellationToken);
        var teachers = await store.ListAsync<TeachingAssignment>(a => a.Year == tt.Year, cancellationToken);
        var names = teachers.GroupBy(a => a.StaffNo).ToDictionary(g => g.Key, g => g.First().TeacherName);
        var lessons = requirements.SelectMany(r =>
        {
            var staff = teachers.FirstOrDefault(a => a.StreamId == r.StreamId && a.SubjectId == r.SubjectId)?.StaffNo ?? "?";
            return Enumerable.Repeat(new TimetableGenerator.Lesson(r.StreamId, r.SubjectId, staff), r.LessonsPerWeek);
        }).ToList();
        var settings = await SettingsAsync(tt, cancellationToken);
        var current = await store.ListAsync<TimetableLesson>(l => l.TimetableId == tt.Id, cancellationToken);
        var keep = request.KeepExisting ? current.Select(Placed).ToList() : [];
        foreach (var k in keep)
        {
            var i = lessons.FindIndex(l => l.StreamId == k.Lesson.StreamId && l.SubjectId == k.Lesson.SubjectId);
            if (i >= 0)
            {
                lessons.RemoveAt(i); // already placed by hand
            }
        }

        var (placed, _) = TimetableGenerator.Generate(lessons, settings, request.Seed ?? 1, fixedLessons: keep);
        foreach (var old in request.KeepExisting ? [] : current)
        {
            store.Remove(old);
        }

        foreach (var p in placed)
        {
            store.Add(new TimetableLesson(tt.Id, p.Day, p.Period, p.Lesson.StreamId, p.Lesson.SubjectId, p.Lesson.StaffNo, names.GetValueOrDefault(p.Lesson.StaffNo, "?")));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    /// <summary>Moves a stream's lesson to another slot; if the stream has a lesson there, the two swap. Every clash is refused.</summary>
    public async Task<Result<TimetableDto>> MoveAsync(string code, MoveLessonRequest request, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        if (await One<ClassStream>(s => s.Code == Norm(request.StreamCode), cancellationToken) is not { } stream)
        {
            return EduErrors.NotFound("Stream", request.StreamCode);
        }

        var lessons = await store.ListAsync<TimetableLesson>(l => l.TimetableId == tt.Id, cancellationToken);
        if (lessons.FirstOrDefault(l => l.StreamId == stream.Id && l.Day == request.Day && l.Period == request.Period) is not { } moving)
        {
            return EduErrors.NotFound("Lesson", $"{stream.Code} day {request.Day} period {request.Period}");
        }

        var other = lessons.FirstOrDefault(l => l.StreamId == stream.Id && l.Day == request.ToDay && l.Period == request.ToPeriod);
        var settings = await SettingsAsync(tt, cancellationToken);
        var rest = lessons.Where(l => l != moving && l != other).Select(Placed).ToList();
        var movingThere = new TimetableGenerator.Placed(Placed(moving).Lesson, request.ToDay, request.ToPeriod);
        var clash = TimetableGenerator.Clash(movingThere, rest, settings);
        if (clash is null && other is not null)
        {
            clash = TimetableGenerator.Clash(new(Placed(other).Lesson, request.Day, request.Period), rest.Append(movingThere), settings);
        }

        if (clash is not null)
        {
            return EduErrors.Invalid($"Cannot move: {clash}.");
        }

        // A swap would break the (slot, stream) unique key half-way through two updates: take the other lesson out first.
        if (other is not null)
        {
            store.Remove(other);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        moving.MoveTo(request.ToDay, request.ToPeriod);
        if (other is not null)
        {
            store.Add(new TimetableLesson(tt.Id, request.Day, request.Period, other.StreamId, other.SubjectId, other.StaffNo, other.TeacherName));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    /// <summary>Places one lesson by hand (building from scratch or adding to a generated week). Every clash is refused.</summary>
    public async Task<Result<TimetableDto>> AddLessonAsync(string code, AddLessonRequest request, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        var stream = await One<ClassStream>(s => s.Code == Norm(request.StreamCode), cancellationToken);
        var subject = await One<Subject>(s => s.Code == Norm(request.SubjectCode), cancellationToken);
        if (stream is null || subject is null)
        {
            return EduErrors.NotFound("Stream or subject", $"{request.StreamCode}/{request.SubjectCode}");
        }

        var teachers = await store.ListAsync<TeachingAssignment>(a => a.Year == tt.Year, cancellationToken);
        var teacher = request.StaffNo is null
            ? teachers.FirstOrDefault(a => a.StreamId == stream.Id && a.SubjectId == subject.Id)
            : teachers.FirstOrDefault(a => a.StaffNo == Norm(request.StaffNo));
        if (teacher is null)
        {
            return EduErrors.Invalid($"No teacher for {subject.Code} in {stream.Code} ({tt.Year}): assign one first or give a staff number of a teacher on staff.");
        }

        var lessons = await store.ListAsync<TimetableLesson>(l => l.TimetableId == tt.Id, cancellationToken);
        var clash = TimetableGenerator.Clash(new(new(stream.Id, subject.Id, teacher.StaffNo), request.Day, request.Period), lessons.Select(Placed), await SettingsAsync(tt, cancellationToken));
        if (clash is not null)
        {
            return EduErrors.Invalid($"Cannot place: {clash}.");
        }

        store.Add(new TimetableLesson(tt.Id, request.Day, request.Period, stream.Id, subject.Id, teacher.StaffNo, teacher.TeacherName));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    public async Task<Result<TimetableDto>> RemoveLessonAsync(string code, string streamCode, int day, int period, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        var stream = await One<ClassStream>(s => s.Code == Norm(streamCode), cancellationToken);
        if (stream is null || await One<TimetableLesson>(l => l.TimetableId == tt.Id && l.StreamId == stream.Id && l.Day == day && l.Period == period, cancellationToken) is not { } lesson)
        {
            return EduErrors.NotFound("Lesson", $"{streamCode} day {day} period {period}");
        }

        store.Remove(lesson);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    public async Task<Result<TimetableDto>> PublishAsync(string code, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        tt.Publish(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(tt, new TimetableFilter(), cancellationToken);
    }

    /// <summary>
    /// The absent teacher's lessons on each school day From..To, each given to a teacher free that period: same subject
    /// first, then the fewest covers in the range. Replaces earlier cover for that teacher on those dates.
    /// </summary>
    public async Task<Result<IReadOnlyList<CoverDto>>> PlanCoverAsync(string code, CoverRequest request, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        if (request.To < request.From || request.To.DayNumber - request.From.DayNumber > 62)
        {
            return EduErrors.Invalid("Cover for 1 to 63 days, From on or before To.");
        }

        var absent = Norm(request.StaffNo);
        var lessons = await store.ListAsync<TimetableLesson>(l => l.TimetableId == tt.Id, cancellationToken);
        var teachers = (await store.ListAsync<TeachingAssignment>(a => a.Year == tt.Year, cancellationToken)).ToList();
        var settings = await SettingsAsync(tt, cancellationToken);
        var existing = await store.ListAsync<LessonCover>(c => c.TimetableId == tt.Id && c.Date >= request.From && c.Date <= request.To, cancellationToken);
        foreach (var old in existing.Where(c => c.AbsentStaffNo == absent))
        {
            store.Remove(old);
        }

        var covers = existing.Where(c => c.AbsentStaffNo != absent).ToList();
        var awayToo = covers.Select(c => (c.Date, c.AbsentStaffNo)).ToHashSet();
        var load = covers.Where(c => c.CoverStaffNo is not null).GroupBy(c => c.CoverStaffNo!).ToDictionary(g => g.Key, g => g.Count());
        var added = new List<LessonCover>();
        for (var date = request.From; date <= request.To; date = date.AddDays(1))
        {
            var day = Timetable.DayOf(date);
            foreach (var lesson in lessons.Where(l => l.StaffNo == absent && l.Day == day).OrderBy(l => l.Period))
            {
                var free = teachers.Select(a => a.StaffNo).Distinct()
                    .Where(t => t != absent && !awayToo.Contains((date, t))
                        && !lessons.Any(l => l.Day == day && l.Period == lesson.Period && l.StaffNo == t)
                        && !settings.Unavailable.Contains((t, day, null)) && !settings.Unavailable.Contains((t, day, lesson.Period))
                        && !covers.Concat(added).Any(c => c.Date == date && c.Period == lesson.Period && c.CoverStaffNo == t))
                    .OrderByDescending(t => teachers.Any(a => a.StaffNo == t && a.SubjectId == lesson.SubjectId))
                    .ThenBy(t => load.GetValueOrDefault(t)).ThenBy(t => t, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (free is not null)
                {
                    load[free] = load.GetValueOrDefault(free) + 1;
                }

                var cover = new LessonCover(tt.Id, date, lesson.Period, lesson.StreamId, lesson.SubjectId, absent, free, free is null ? null : teachers.First(a => a.StaffNo == free).TeacherName);
                store.Add(cover);
                added.Add(cover);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await CoverDtosAsync(added, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<CoverDto>>> CoversAsync(string code, DateOnly date, CancellationToken cancellationToken)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), cancellationToken) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        return await CoverDtosAsync(await store.ListAsync<LessonCover>(c => c.TimetableId == tt.Id && c.Date == date, cancellationToken), cancellationToken);
    }

    private static TimetableGenerator.Placed Placed(TimetableLesson l) => new(new(l.StreamId, l.SubjectId, l.StaffNo), l.Day, l.Period);

    private async Task<TimetableGenerator.Settings> SettingsAsync(Timetable tt, CancellationToken ct) =>
        new(tt.DaysPerWeek, tt.PeriodsPerDay, tt.MaxSubjectPerDay, tt.TeacherMaxPerDay,
            (await store.ListAsync<TeacherUnavailability>(u => u.TimetableId == tt.Id, ct)).Select(u => (u.StaffNo, u.Day, u.Period)).ToHashSet());

    private async Task<Result<IReadOnlyList<CoverDto>>> CoverDtosAsync(IEnumerable<LessonCover> covers, CancellationToken ct)
    {
        var streams = (await store.ListAsync<ClassStream>(null, ct)).ToDictionary(s => s.Id, s => s.Code);
        var subjects = (await store.ListAsync<Subject>(null, ct)).ToDictionary(s => s.Id, s => s.Code);
        return Result<IReadOnlyList<CoverDto>>.Success([.. covers.OrderBy(c => c.Date).ThenBy(c => c.Period).ThenBy(c => streams[c.StreamId])
            .Select(c => new CoverDto(c.Date, c.Period, streams[c.StreamId], subjects[c.SubjectId], c.AbsentStaffNo, c.CoverStaffNo, c.CoverName))]);
    }

    /// <summary>Unplaced = requirements minus the lessons in the timetable (whether generated or placed by hand).</summary>
    private async Task<TimetableDto> DtoAsync(Timetable tt, TimetableFilter f, CancellationToken ct)
    {
        var term = (await One<Term>(t => t.Id == tt.TermId, ct))!;
        var streamRows = (await store.ListAsync<ClassStream>(null, ct)).ToDictionary(s => s.Id);
        var streams = streamRows.ToDictionary(s => s.Key, s => s.Value.Code);
        var gradeCodes = (await store.ListAsync<Grade>(null, ct)).ToDictionary(g => g.Id, g => g.Code);
        var subjectRows = (await store.ListAsync<Subject>(null, ct)).ToDictionary(s => s.Id);
        var subjects = subjectRows.ToDictionary(s => s.Key, s => s.Value.Code);
        var (stream, grade, staff) = (f.Stream is null ? null : Norm(f.Stream), f.Grade is null ? null : Norm(f.Grade), f.StaffNo is null ? null : Norm(f.StaffNo));
        var all = await store.ListAsync<TimetableLesson>(l => l.TimetableId == tt.Id, ct);
        var lessons = all
            .Where(l => (stream is null || streams[l.StreamId] == stream) && (staff is null || l.StaffNo == staff)
                && (grade is null || gradeCodes[streamRows[l.StreamId].GradeId] == grade)
                && (f.Department is null || string.Equals(subjectRows[l.SubjectId].Department, f.Department.Trim(), StringComparison.OrdinalIgnoreCase))
                && (f.Day is null || l.Day == f.Day) && (f.Period is null || l.Period == f.Period))
            .OrderBy(l => streams[l.StreamId]).ThenBy(l => l.Day).ThenBy(l => l.Period)
            .Select(l => new LessonDto(l.Day, l.Period, streams[l.StreamId], subjects[l.SubjectId], l.StaffNo, l.TeacherName)).ToList();
        var required = await store.ListAsync<TimetableRequirement>(r => r.TimetableId == tt.Id, ct);
        var teachers = await store.ListAsync<TeachingAssignment>(a => a.Year == tt.Year, ct);
        var unplaced = required
            .Select(r => (r, Missing: r.LessonsPerWeek - all.Count(l => l.StreamId == r.StreamId && l.SubjectId == r.SubjectId)))
            .Where(x => x.Missing > 0)
            .Select(x => new UnplacedDto(streams[x.r.StreamId], subjects[x.r.SubjectId],
                teachers.FirstOrDefault(a => a.StreamId == x.r.StreamId && a.SubjectId == x.r.SubjectId)?.StaffNo ?? "?", x.Missing))
            .OrderBy(u => u.StreamCode).ThenBy(u => u.SubjectCode).ToList();
        var requirements = required
            .Select(r => new RequirementInput(streams[r.StreamId], subjects[r.SubjectId], r.LessonsPerWeek)).OrderBy(r => r.StreamCode).ThenBy(r => r.SubjectCode).ToList();
        var unavailable = (await store.ListAsync<TeacherUnavailability>(u => u.TimetableId == tt.Id, ct)).Select(u => new UnavailableInput(u.StaffNo, u.Day, u.Period)).ToList();
        return new TimetableDto(tt.Code, tt.Name, term.Code, tt.DaysPerWeek, tt.PeriodsPerDay, tt.MaxSubjectPerDay, tt.TeacherMaxPerDay, tt.PublishedAt is not null,
            requirements, unavailable, lessons, unplaced);
    }

    private async Task<Result<Timetable>> VisibleAsync(string code, CancellationToken ct)
    {
        if (await One<Timetable>(t => t.Code == Norm(code), ct) is not { } tt)
        {
            return EduErrors.NotFound("Timetable", code);
        }

        return tt.PublishedAt is not null || currentUser.HasPermission(ManageTimetables) ? tt : EduErrors.NotPublished(tt.Code);
    }

    private async Task<T?> One<T>(System.Linq.Expressions.Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity => (await store.ListAsync(where, ct)).FirstOrDefault();

    private static string Norm(string? code) => SchoolService.Norm(code);
}
