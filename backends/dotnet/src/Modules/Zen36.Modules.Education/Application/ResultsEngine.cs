using Zen36.Modules.Education.Domain;

namespace Zen36.Modules.Education.Application;

/// <summary>What orders students for positions: mean score (default), total marks, or mean points.</summary>
public enum RankBy
{
    Mean,
    Total,
    Points,
}

public sealed record ExamPart(Guid ExamId, decimal Weight, decimal OutOf);

public sealed record ScoreRow(Guid StudentId, Guid SubjectId, decimal Score);

public sealed record SubjectScore(Guid SubjectId, decimal Score, string Grade, decimal Points, string? Remark, int StreamPosition, int GradePosition);

public sealed record StudentResult(
    Guid StudentId, Guid StreamId, IReadOnlyList<SubjectScore> Subjects, decimal Total, decimal Mean, string MeanGrade, decimal MeanPoints,
    string? Remark, int StreamPosition, int StreamCount, int GradePosition, int GradeCount);

public sealed record StreamStat(Guid StreamId, int Students, decimal Mean, string Grade, int Rank);

public sealed record SubjectStreamStat(Guid SubjectId, Guid StreamId, int Entries, decimal Mean, string Grade, int Rank, decimal GradeMean);

/// <summary>Pure ranking maths (no database): combines exams, grades scores and gives competition positions (1, 2, 2, 4).</summary>
public static class ResultsEngine
{
    /// <summary>Per student and subject: weighted percentage over the parts sat (missing parts are left out, not counted as 0).</summary>
    public static List<ScoreRow> Combine(IReadOnlyList<ExamPart> parts, IEnumerable<Mark> marks)
    {
        var byExam = parts.ToDictionary(p => p.ExamId);
        return [.. marks.Where(m => byExam.ContainsKey(m.ExamId))
            .GroupBy(m => (m.StudentId, m.SubjectId))
            .Select(g =>
            {
                var weight = g.Sum(m => byExam[m.ExamId].Weight);
                var score = g.Sum(m => m.Score / byExam[m.ExamId].OutOf * 100m * byExam[m.ExamId].Weight) / weight;
                return new ScoreRow(g.Key.StudentId, g.Key.SubjectId, Round(score));
            })];
    }

    /// <summary>Ranks the students of one grade. <paramref name="streamOf"/>: each student's stream that year (others are ignored).</summary>
    public static List<StudentResult> Rank(IEnumerable<ScoreRow> scores, IReadOnlyDictionary<Guid, Guid> streamOf, GradingScale scale, RankBy rankBy)
    {
        var rows = scores.Where(s => streamOf.ContainsKey(s.StudentId)).ToList();
        var subjectStream = Positions(rows.Select(r => ((r.StudentId, r.SubjectId), (streamOf[r.StudentId], r.SubjectId), r.Score)));
        var subjectGrade = Positions(rows.Select(r => ((r.StudentId, r.SubjectId), r.SubjectId, r.Score)));

        var students = rows.GroupBy(r => r.StudentId).Select(g =>
        {
            var subjects = g.OrderBy(r => r.SubjectId).Select(r =>
            {
                var band = scale.For(r.Score);
                return new SubjectScore(r.SubjectId, r.Score, band.Grade, band.Points, band.Remark, subjectStream[(r.StudentId, r.SubjectId)], subjectGrade[(r.StudentId, r.SubjectId)]);
            }).ToList();
            var total = subjects.Sum(s => s.Score);
            var mean = Round(total / subjects.Count);
            var meanBand = scale.For(mean);
            return (Id: g.Key, Stream: streamOf[g.Key], Subjects: subjects, Total: total, Mean: mean, Band: meanBand, Points: Round(subjects.Average(s => s.Points)));
        }).ToList();

        decimal Key((Guid Id, Guid Stream, List<SubjectScore> Subjects, decimal Total, decimal Mean, GradeBand Band, decimal Points) s) =>
            rankBy switch { RankBy.Total => s.Total, RankBy.Points => s.Points, _ => s.Mean };

        var inStream = Positions(students.Select(s => (s.Id, s.Stream, Key(s))));
        var inGrade = Positions(students.Select(s => (s.Id, 0, Key(s))));
        var streamCounts = students.GroupBy(s => s.Stream).ToDictionary(g => g.Key, g => g.Count());

        return [.. students
            .Select(s => new StudentResult(s.Id, s.Stream, s.Subjects, s.Total, s.Mean, s.Band.Grade, s.Points, s.Band.Remark,
                inStream[s.Id], streamCounts[s.Stream], inGrade[s.Id], students.Count))
            .OrderBy(r => r.GradePosition).ThenBy(r => r.StudentId)];
    }

    /// <summary>Streams of the grade by mean of their students' means: the leading stream has rank 1.</summary>
    public static List<StreamStat> Streams(IReadOnlyList<StudentResult> results, GradingScale scale)
    {
        var stats = results.GroupBy(r => r.StreamId).Select(g => (Id: g.Key, Count: g.Count(), Mean: Round(g.Average(r => r.Mean)))).ToList();
        var rank = Positions(stats.Select(s => (s.Id, 0, s.Mean)));
        return [.. stats.Select(s => new StreamStat(s.Id, s.Count, s.Mean, scale.For(s.Mean).Grade, rank[s.Id])).OrderBy(s => s.Rank)];
    }

    /// <summary>Each subject in each stream, ranked among the grade's streams for that subject, with the grade's subject mean.</summary>
    public static List<SubjectStreamStat> SubjectStreams(IReadOnlyList<StudentResult> results, GradingScale scale)
    {
        var flat = results.SelectMany(r => r.Subjects.Select(s => (r.StreamId, s.SubjectId, s.Score))).ToList();
        var gradeMeans = flat.GroupBy(f => f.SubjectId).ToDictionary(g => g.Key, g => Round(g.Average(f => f.Score)));
        var stats = flat.GroupBy(f => (f.SubjectId, f.StreamId)).Select(g => (g.Key, Count: g.Count(), Mean: Round(g.Average(f => f.Score)))).ToList();
        var rank = Positions(stats.Select(s => (s.Key, s.Key.SubjectId, s.Mean)));
        return [.. stats
            .Select(s => new SubjectStreamStat(s.Key.SubjectId, s.Key.StreamId, s.Count, s.Mean, scale.For(s.Mean).Grade, rank[s.Key], gradeMeans[s.Key.SubjectId]))
            .OrderBy(s => s.SubjectId).ThenBy(s => s.Rank)];
    }

    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Competition ranking inside each group: 1 + how many in the group scored strictly more.</summary>
    private static Dictionary<TId, int> Positions<TId, TGroup>(IEnumerable<(TId Id, TGroup Group, decimal Key)> items)
        where TId : notnull
    {
        var result = new Dictionary<TId, int>();
        foreach (var group in items.GroupBy(i => i.Group))
        {
            var keys = group.Select(i => i.Key).ToList();
            foreach (var item in group)
            {
                result[item.Id] = 1 + keys.Count(k => k > item.Key);
            }
        }

        return result;
    }
}
