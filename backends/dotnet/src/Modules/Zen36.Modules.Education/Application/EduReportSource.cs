using Zen36.Modules.Education.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Education.Application;

/// <summary>Exam analysis for the rpt catalogue: merit list, leading stream, subject and teacher performance, trends.</summary>
public sealed class EduReportSource(ExamService exams, IEducationRepository store, IBoardingService boarding, ITimetableService timetables, IAttendanceService attendance) : IReportSource
{
    public const string Permission = "edu.reports.view";

    private static readonly ReportParameter Source = new("source", "Exam or combination", ReportParameterType.Text, Required: true);

    private static readonly ReportParameter GradeRequired = new("grade", "Grade", ReportParameterType.Text, Required: true);

    private static readonly ReportParameter YearRequired = new("year", "Year", ReportParameterType.Number, Required: true);

    private static ReportColumn Num(string key, string label) => new(key, label, ReportColumnType.Number);

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("edu.merit_list", "Merit list", "edu", Permission, "Students of a grade by position, with stream position.",
            [Source, GradeRequired, new("stream", "Stream", ReportParameterType.Text)],
            [Num("gradePosition", "Pos"), Num("streamPosition", "Stream pos"), new("admissionNo", "Adm no"), new("name", "Name"), new("stream", "Stream"),
                Num("subjects", "Subjects"), Num("total", "Total"), Num("mean", "Mean"), new("grade", "Grade"), Num("points", "Points")]),
        new("edu.stream_ranking", "Stream ranking", "edu", Permission, "Streams of a grade by mean score: rank 1 is the leading stream.",
            [Source, GradeRequired],
            [Num("rank", "Rank"), new("stream", "Stream"), new("classTeacher", "Class teacher"), Num("students", "Students"), Num("mean", "Mean"), new("grade", "Grade"), Num("deviation", "vs grade mean")]),
        new("edu.subject_analysis", "Subject analysis", "edu", Permission, "Each subject in each stream, ranked among the grade's streams.",
            [Source, GradeRequired],
            [new("subject", "Subject"), new("stream", "Stream"), new("teacher", "Teacher"), Num("entries", "Entries"), Num("mean", "Mean"), new("grade", "Grade"),
                Num("rank", "Rank"), Num("gradeMean", "Grade mean"), Num("deviation", "Deviation")]),
        new("edu.teacher_performance", "Subject teacher performance", "edu", Permission, "Each teacher per subject: mean across the streams they teach, against the grade's subject mean.",
            [Source, new("grade", "Grade", ReportParameterType.Text)],
            [new("gradeCode", "Grade"), new("subject", "Subject"), new("teacher", "Teacher"), new("staffNo", "Staff no"), new("streams", "Streams"), Num("entries", "Entries"),
                Num("mean", "Mean"), new("grade", "Grade"), Num("deviation", "vs grade subject mean"), Num("rank", "Rank in subject")]),
        new("edu.class_teacher_performance", "Class teacher performance", "edu", Permission, "Each class teacher by their stream's mean, ranked in the grade.",
            [Source, new("grade", "Grade", ReportParameterType.Text)],
            [new("gradeCode", "Grade"), Num("rank", "Rank"), new("stream", "Stream"), new("classTeacher", "Class teacher"), Num("students", "Students"), Num("mean", "Mean"), new("grade", "Grade")]),
        new("edu.grade_trend", "Grade trend", "edu", Permission, "A grade's mean and leading stream for each published exam and combination of the year.",
            [GradeRequired, YearRequired],
            [new("source", "Exam / combination"), new("date", "Date", ReportColumnType.Date), Num("students", "Students"), Num("mean", "Mean"), new("grade", "Grade"),
                new("leadingStream", "Leading stream"), Num("leadingMean", "Its mean"), Num("change", "Change")]),
        new("edu.student_trend", "Student trend", "edu", Permission, "One student's mean and positions for each published exam and combination of the year.",
            [new("admissionNo", "Admission no", ReportParameterType.Text, Required: true), YearRequired],
            [new("source", "Exam / combination"), new("date", "Date", ReportColumnType.Date), Num("mean", "Mean"), new("grade", "Grade"), Num("streamPosition", "Stream pos"),
                Num("streamCount", "Of"), Num("gradePosition", "Grade pos"), Num("gradeCount", "Of"), Num("change", "Change")]),
        new("edu.duty_roster", "Teacher on duty roster", "edu", Permission, "Who is on duty in each slot of a roster.",
            [new("roster", "Roster", ReportParameterType.Text, Required: true)],
            [new("from", "From", ReportColumnType.Date), new("to", "To", ReportColumnType.Date), new("teachers", "Teachers on duty")]),
        new("edu.timetable", "Timetable", "edu", Permission, "Lessons of a timetable by day and period, for a stream, grade, department or teacher.",
            [new("timetable", "Timetable", ReportParameterType.Text, Required: true), new("stream", "Stream", ReportParameterType.Text), new("grade", "Grade", ReportParameterType.Text),
                new("department", "Department", ReportParameterType.Text), new("teacher", "Teacher staff no", ReportParameterType.Text)],
            [Num("day", "Day"), Num("period", "Period"), new("stream", "Stream"), new("subject", "Subject"), new("teacher", "Teacher")]),
        new("edu.boarding_list", "Boarding list", "edu", Permission, "Boarders of a term by dormitory and bed.",
            [new("term", "Term", ReportParameterType.Text, Required: true), new("dormitory", "Dormitory", ReportParameterType.Text)],
            [new("dormitory", "Dormitory"), new("bed", "Bed"), new("admissionNo", "Adm no"), new("name", "Name"), new("gender", "Gender")]),
        new("edu.attendance", "Attendance", "edu", Permission, "Days present, late, absent and excused per student in a term, lowest attendance first (students with no register yet last).",
            [new("term", "Term", ReportParameterType.Text, Required: true), new("stream", "Stream", ReportParameterType.Text)],
            [new("stream", "Stream"), new("admissionNo", "Adm no"), new("name", "Name"), Num("days", "Days"), Num("present", "Present"), Num("late", "Late"),
                Num("absent", "Absent"), Num("excused", "Excused"), Num("rate", "Attendance %")]),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        switch (code)
        {
            case "edu.grade_trend":
                return await GradeTrendAsync(args.Text("grade")!, (int)args.Number("year")!.Value, cancellationToken);
            case "edu.student_trend":
                return await StudentTrendAsync(args.Text("admissionNo")!, (int)args.Number("year")!.Value, cancellationToken);
            case "edu.duty_roster":
                var roster = await boarding.GetRosterAsync(args.Text("roster")!, cancellationToken);
                return roster.IsFailure ? roster.Error : new ReportDataset([.. roster.Value.Slots.Select(s => (IReadOnlyList<object?>)[s.From, s.To,
                    string.Join(", ", s.Teachers.Select(t => t.Name))])], Notes: roster.Value.ShortSlots.Count == 0 ? null : [$"{roster.Value.ShortSlots.Count} slot(s) short of teachers"]);
            case "edu.timetable":
                var tt = await timetables.GetAsync(args.Text("timetable")!, new(args.Text("stream"), args.Text("grade"), args.Text("department"), args.Text("teacher")), cancellationToken);
                return tt.IsFailure ? tt.Error : new ReportDataset([.. tt.Value.Lessons.OrderBy(l => l.Day).ThenBy(l => l.Period).ThenBy(l => l.StreamCode)
                    .Select(l => (IReadOnlyList<object?>)[l.Day, l.Period, l.StreamCode, l.SubjectCode, l.TeacherName])]);
            case "edu.attendance":
                var summary = await attendance.SummaryAsync(args.Text("term")!, args.Text("stream"), null, cancellationToken);
                return summary.IsFailure ? summary.Error : new ReportDataset([.. summary.Value.OrderBy(a => a.Days == 0).ThenBy(a => a.Rate).ThenBy(a => a.AdmissionNo)
                    .Select(a => (IReadOnlyList<object?>)[a.StreamCode, a.AdmissionNo, a.Name, a.Days, a.Present, a.Late, a.Absent, a.Excused, a.Rate])]);
            case "edu.boarding_list":
                var boarders = await boarding.ListBoardersAsync(args.Text("term")!, args.Text("dormitory"), cancellationToken);
                return boarders.IsFailure ? boarders.Error : new ReportDataset([.. boarders.Value.Select(b => (IReadOnlyList<object?>)[b.DormitoryName, b.BedNo, b.AdmissionNo, b.Name, b.Gender])],
                    [null, null, null, $"{boarders.Value.Count} boarders", null]);
        }

        var grades = await GradesAsync(args.Text("grade"), cancellationToken);
        if (grades.IsFailure)
        {
            return grades.Error;
        }

        var rows = new List<IReadOnlyList<object?>>();
        foreach (var grade in grades.Value)
        {
            var computed = await exams.ComputeAsync(args.Text("source")!, grade, cancellationToken);
            if (computed.IsFailure)
            {
                return computed.Error;
            }

            rows.AddRange(code switch
            {
                "edu.merit_list" => MeritList(computed.Value, args.Text("stream")),
                "edu.stream_ranking" => StreamRanking(computed.Value),
                "edu.subject_analysis" => SubjectAnalysis(computed.Value),
                "edu.teacher_performance" => TeacherPerformance(computed.Value),
                "edu.class_teacher_performance" => ClassTeachers(computed.Value),
                _ => [],
            });
        }

        return new ReportDataset(rows);
    }

    private static IEnumerable<IReadOnlyList<object?>> MeritList(GradeResults r, string? stream) =>
        r.Results.Where(x => stream is null || r.Streams[x.StreamId].Code == SchoolService.Norm(stream))
            .Select(x => (IReadOnlyList<object?>)[x.GradePosition, x.StreamPosition, r.Students[x.StudentId].AdmissionNo, r.Students[x.StudentId].FullName,
                r.Streams[x.StreamId].Name, x.Subjects.Count, x.Total, x.Mean, x.MeanGrade, x.MeanPoints]);

    private static IEnumerable<IReadOnlyList<object?>> StreamRanking(GradeResults r)
    {
        var gradeMean = r.Results.Count == 0 ? 0 : ResultsEngine.Round(r.Results.Average(x => x.Mean));
        return ResultsEngine.Streams(r.Results, r.Scale).Select(s => (IReadOnlyList<object?>)[s.Rank, r.Streams[s.StreamId].Name, r.TeacherOf(s.StreamId, null)?.TeacherName,
            s.Students, s.Mean, s.Grade, s.Mean - gradeMean]);
    }

    private static IEnumerable<IReadOnlyList<object?>> SubjectAnalysis(GradeResults r) =>
        ResultsEngine.SubjectStreams(r.Results, r.Scale).OrderBy(s => r.Subjects[s.SubjectId].Code).ThenBy(s => s.Rank)
            .Select(s => (IReadOnlyList<object?>)[r.Subjects[s.SubjectId].Name, r.Streams[s.StreamId].Name, r.TeacherOf(s.StreamId, s.SubjectId)?.TeacherName,
                s.Entries, s.Mean, s.Grade, s.Rank, s.GradeMean, s.Mean - s.GradeMean]);

    /// <summary>A teacher of two streams in a subject is judged on all their students together (weighted by entries).</summary>
    private static IEnumerable<IReadOnlyList<object?>> TeacherPerformance(GradeResults r)
    {
        var rows = ResultsEngine.SubjectStreams(r.Results, r.Scale)
            .GroupBy(s => (s.SubjectId, Staff: r.TeacherOf(s.StreamId, s.SubjectId)?.StaffNo))
            .Select(g =>
            {
                var entries = g.Sum(s => s.Entries);
                var mean = ResultsEngine.Round(g.Sum(s => s.Mean * s.Entries) / entries);
                var teacher = g.Key.Staff is null ? null : r.TeacherOf(g.First().StreamId, g.Key.SubjectId);
                return (g.Key.SubjectId, Teacher: teacher, Streams: string.Join(", ", g.Select(s => r.Streams[s.StreamId].Name).Order()), Entries: entries, Mean: mean,
                    Deviation: mean - g.First().GradeMean);
            }).ToList();
        return rows.OrderBy(x => r.Subjects[x.SubjectId].Code).ThenByDescending(x => x.Mean).Select(x => (IReadOnlyList<object?>)[
            r.Grade.Code, r.Subjects[x.SubjectId].Name, x.Teacher?.TeacherName ?? "(not assigned)", x.Teacher?.StaffNo, x.Streams, x.Entries, x.Mean,
            r.Scale.For(x.Mean).Grade, x.Deviation, 1 + rows.Count(o => o.SubjectId == x.SubjectId && o.Mean > x.Mean)]);
    }

    private static IEnumerable<IReadOnlyList<object?>> ClassTeachers(GradeResults r) =>
        ResultsEngine.Streams(r.Results, r.Scale).Select(s => (IReadOnlyList<object?>)[r.Grade.Code, s.Rank, r.Streams[s.StreamId].Name,
            r.TeacherOf(s.StreamId, null)?.TeacherName ?? "(not assigned)", s.Students, s.Mean, s.Grade]);

    private async Task<Result<ReportDataset>> GradeTrendAsync(string gradeCode, int year, CancellationToken ct)
    {
        var grades = await GradesAsync(gradeCode, ct);
        if (grades.IsFailure)
        {
            return grades.Error;
        }

        var rows = new List<IReadOnlyList<object?>>();
        decimal? previous = null;
        foreach (var source in await SourcesAsync(year, ct))
        {
            var computed = await exams.ComputeAsync(source.Code, grades.Value[0], ct);
            if (computed.IsFailure || computed.Value.Results.Count == 0)
            {
                continue;
            }

            var r = computed.Value;
            var mean = ResultsEngine.Round(r.Results.Average(x => x.Mean));
            var lead = ResultsEngine.Streams(r.Results, r.Scale)[0];
            rows.Add([source.Name, source.Date, r.Results.Count, mean, r.Scale.For(mean).Grade, r.Streams[lead.StreamId].Name, lead.Mean, mean - previous]);
            previous = mean;
        }

        return new ReportDataset(rows);
    }

    private async Task<Result<ReportDataset>> StudentTrendAsync(string admissionNo, int year, CancellationToken ct)
    {
        var adm = SchoolService.Norm(admissionNo);
        if ((await store.ListAsync<Student>(s => s.AdmissionNo == adm, ct)).FirstOrDefault() is not { } student)
        {
            return EduErrors.NotFound("Student", admissionNo);
        }

        var enrolment = (await store.ListAsync<Enrolment>(e => e.StudentId == student.Id && e.Year == year, ct)).FirstOrDefault();
        var stream = enrolment is null ? null : (await store.ListAsync<ClassStream>(s => s.Id == enrolment.StreamId, ct)).FirstOrDefault();
        var grade = stream is null ? null : (await store.ListAsync<Grade>(g => g.Id == stream.GradeId, ct)).FirstOrDefault();
        if (grade is null)
        {
            return EduErrors.NotFound("Enrolment", $"{student.AdmissionNo} {year}");
        }

        var rows = new List<IReadOnlyList<object?>>();
        decimal? previous = null;
        foreach (var source in await SourcesAsync(year, ct))
        {
            var computed = await exams.ComputeAsync(source.Code, grade, ct);
            if (computed.IsFailure || computed.Value.Results.FirstOrDefault(x => x.StudentId == student.Id) is not { } x)
            {
                continue;
            }

            rows.Add([source.Name, source.Date, x.Mean, x.MeanGrade, x.StreamPosition, x.StreamCount, x.GradePosition, x.GradeCount, x.Mean - previous]);
            previous = x.Mean;
        }

        return new ReportDataset(rows);
    }

    /// <summary>Published exams and combinations of the year in date order (a combination dates from its last exam).</summary>
    private async Task<List<ResultSource>> SourcesAsync(int year, CancellationToken ct)
    {
        var codes = (await store.ListAsync<Exam>(e => e.Year == year, ct)).Select(e => e.Code)
            .Concat((await store.ListAsync<Combination>(c => c.Year == year, ct)).Select(c => c.Code));
        var sources = new List<ResultSource>();
        foreach (var code in codes)
        {
            if (await exams.SourceAsync(code, ct) is { IsSuccess: true } s && s.Value.Published)
            {
                sources.Add(s.Value);
            }
        }

        return [.. sources.OrderBy(s => s.Date).ThenBy(s => s.Parts.Count).ThenBy(s => s.Code)];
    }

    private async Task<Result<List<Grade>>> GradesAsync(string? code, CancellationToken ct)
    {
        var grades = (await store.ListAsync<Grade>(null, ct)).OrderBy(g => g.Level).ToList();
        if (code is null)
        {
            return grades;
        }

        var one = grades.Where(g => g.Code == SchoolService.Norm(code)).ToList();
        return one.Count == 1 ? one : EduErrors.NotFound("Grade", code);
    }
}
