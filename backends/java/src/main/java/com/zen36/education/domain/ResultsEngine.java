package com.zen36.education.domain;

import java.math.BigDecimal;
import java.math.MathContext;
import java.math.RoundingMode;
import java.util.Collection;
import java.util.Comparator;
import java.util.IdentityHashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/** The maths of results, without the database: puts exams together, grades scores and gives positions (1, 2, 2, 4). */
public final class ResultsEngine {

    private static final MathContext EXACT = MathContext.DECIMAL128;

    private ResultsEngine() { }

    public record Part(UUID examId, BigDecimal weight, BigDecimal outOf) { }

    public record Score(UUID studentId, UUID subjectId, BigDecimal score) { }

    public record SubjectScore(UUID subjectId, BigDecimal score, GradeBand band, int streamPosition, int gradePosition) { }

    public record StudentResult(UUID studentId, UUID streamId, List<SubjectScore> subjects, BigDecimal total, BigDecimal mean, GradeBand band, BigDecimal meanPoints, int streamPosition,
                                int streamCount, int gradePosition, int gradeCount) { }

    public record StreamStat(UUID streamId, int students, BigDecimal mean, String grade, int rank) { }

    public record SubjectStat(UUID subjectId, UUID streamId, int entries, BigDecimal mean, String grade, int rank, BigDecimal gradeMean) { }

    public static BigDecimal round(BigDecimal value) { return value.setScale(2, RoundingMode.HALF_UP); }

    private static BigDecimal sum(Stream<BigDecimal> values) { return values.reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** 0 without values. */
    public static BigDecimal mean(List<BigDecimal> values) { return values.isEmpty() ? BigDecimal.ZERO : round(sum(values.stream()).divide(BigDecimal.valueOf(values.size()), EXACT)); }

    private static <T, K> Map<K, List<T>> groups(Collection<T> items, Function<T, K> key) { return items.stream().collect(Collectors.groupingBy(key, LinkedHashMap::new, Collectors.toList())); }

    /** Per student and subject the weighted percentage over the parts sat; a missed part is left out, not counted as 0. */
    public static List<Score> combine(List<Part> parts, List<Mark> marks) {
        var partOf = parts.stream().collect(Collectors.toMap(Part::examId, p -> p));
        return groups(marks, m -> List.of(m.getStudentId(), m.getSubjectId())).values().stream().map(own -> {
            var weight = sum(own.stream().map(m -> partOf.get(m.getExamId()).weight()));
            var points = sum(own.stream().map(m -> {
                var part = partOf.get(m.getExamId());
                return m.getScore().multiply(GradingScale.HUNDRED).multiply(part.weight()).divide(part.outOf(), EXACT);
            }));
            return new Score(own.getFirst().getStudentId(), own.getFirst().getSubjectId(), round(points.divide(weight, EXACT)));
        }).toList();
    }

    private record Student(UUID id, UUID streamId, List<Score> scores, BigDecimal total, BigDecimal mean, BigDecimal meanPoints) { }

    /** Ranks the students of one grade. streamOf: the stream of each that year; others are left out. */
    public static List<StudentResult> rank(List<Score> scores, Map<UUID, UUID> streamOf, GradingScale scale, RankBy rankBy) {
        var rows = scores.stream().filter(s -> streamOf.containsKey(s.studentId())).toList();
        var subjectInStream = positions(rows, s -> List.of(streamOf.get(s.studentId()), s.subjectId()), Score::score);
        var subjectInGrade = positions(rows, Score::subjectId, Score::score);
        var students = groups(rows, Score::studentId).entrySet().stream().map(e -> new Student(e.getKey(), streamOf.get(e.getKey()), e.getValue(), sum(e.getValue().stream().map(Score::score)),
            mean(e.getValue().stream().map(Score::score).toList()), mean(e.getValue().stream().map(s -> scale.bandOf(s.score()).getPoints()).toList()))).toList();
        Function<Student, BigDecimal> by = switch (rankBy) {
            case Total -> Student::total;
            case Points -> Student::meanPoints;
            case Mean -> Student::mean;
        };
        var inStream = positions(students, Student::streamId, by);
        var inGrade = positions(students, s -> "", by);
        var streams = groups(students, Student::streamId);
        return students.stream().map(s -> new StudentResult(s.id(), s.streamId(),
                s.scores().stream().map(x -> new SubjectScore(x.subjectId(), x.score(), scale.bandOf(x.score()), subjectInStream.get(x), subjectInGrade.get(x))).toList(), s.total(), s.mean(),
                scale.bandOf(s.mean()), s.meanPoints(), inStream.get(s), streams.get(s.streamId()).size(), inGrade.get(s), students.size()))
            .sorted(Comparator.comparing(StudentResult::gradePosition).thenComparing(r -> r.studentId().toString())).toList();
    }

    private record Group(List<UUID> key, int size, BigDecimal mean) { }

    /** The streams by the mean of their students' means, the leading one first. */
    public static List<StreamStat> streams(List<StudentResult> results, GradingScale scale) {
        var stats = groups(results, StudentResult::streamId).entrySet().stream()
            .map(e -> new Group(List.of(e.getKey()), e.getValue().size(), mean(e.getValue().stream().map(StudentResult::mean).toList()))).toList();
        var rank = positions(stats, s -> "", Group::mean);
        return stats.stream().map(s -> new StreamStat(s.key().getFirst(), s.size(), s.mean(), scale.bandOf(s.mean()).getGrade(), rank.get(s))).sorted(Comparator.comparing(StreamStat::rank)).toList();
    }

    /** Each subject in each stream, ranked among the streams for that subject. */
    public static List<SubjectStat> subjects(List<StudentResult> results, GradingScale scale) {
        record Entry(UUID subjectId, UUID streamId, BigDecimal score) { }
        var entries = results.stream().flatMap(r -> r.subjects().stream().map(s -> new Entry(s.subjectId(), r.streamId(), s.score()))).toList();
        Function<List<Entry>, BigDecimal> average = list -> mean(list.stream().map(Entry::score).toList());
        var gradeMeans = groups(entries, Entry::subjectId).entrySet().stream().collect(Collectors.toMap(Map.Entry::getKey, e -> average.apply(e.getValue())));
        var stats = groups(entries, e -> List.of(e.subjectId(), e.streamId())).entrySet().stream().map(e -> new Group(e.getKey(), e.getValue().size(), average.apply(e.getValue()))).toList();
        var rank = positions(stats, s -> s.key().getFirst(), Group::mean);
        return stats.stream().map(s -> new SubjectStat(s.key().getFirst(), s.key().getLast(), s.size(), s.mean(), scale.bandOf(s.mean()).getGrade(), rank.get(s), gradeMeans.get(s.key().getFirst())))
            .toList();
    }

    /** Inside each group: 1 and how many scored more. */
    private static <T> Map<T, Integer> positions(List<T> items, Function<T, Object> group, Function<T, BigDecimal> score) {
        var result = new IdentityHashMap<T, Integer>();
        for (var own : groups(items, group).values()) {
            var sorted = own.stream().sorted(Comparator.comparing(score).reversed()).toList();
            for (var i = 0; i < sorted.size(); i++) {
                var tied = i > 0 && score.apply(sorted.get(i)).compareTo(score.apply(sorted.get(i - 1))) == 0;
                result.put(sorted.get(i), tied ? result.get(sorted.get(i - 1)) : i + 1);
            }
        }
        return result;
    }
}
