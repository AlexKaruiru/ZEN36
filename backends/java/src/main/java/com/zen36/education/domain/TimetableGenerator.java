package com.zen36.education.domain;

import java.util.Comparator;
import java.util.HashMap;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.Random;
import java.util.Set;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.IntStream;
import java.util.stream.Stream;

/**
 * Builds a week without clashes: a stream and a teacher are in one lesson at a time, nobody teaches when not available, and the limits per day hold. The hardest lessons go
 * first (busiest teachers and streams), each where subjects and teachers stay spread; one blocking lesson may move elsewhere. When something is left over it starts again in
 * another order and keeps the best week. The same seed gives the same week.
 */
public final class TimetableGenerator {

    private static final int ATTEMPTS = 40;

    private TimetableGenerator() { }

    public record Lesson(UUID streamId, UUID subjectId, String staffNo) { }

    /** period: null for the whole day. */
    public record Busy(String staffNo, int day, Integer period) { }

    /** teacherMaxPerDay: 0 for no limit. */
    public record Settings(int days, int periods, int maxSubjectPerDay, int teacherMaxPerDay, Set<Busy> unavailable) {

        public boolean available(String staffNo, int day, int period) { return !unavailable.contains(new Busy(staffNo, day, null)) && !unavailable.contains(new Busy(staffNo, day, period)); }
    }

    public record Placed(Lesson lesson, int day, int period) {

        private boolean at(int otherDay, int otherPeriod) { return day == otherDay && period == otherPeriod; }
    }

    private record Slot(int day, int period) { }

    /** At a slot, or on a day: of a stream, a teacher or a subject in a stream. */
    private record Key(Object when, Object whose) { }

    private record Week(List<Placed> placed, int unplaced) { }

    /** The lessons placed around those placed by hand, which stay where they are. Lessons that fit nowhere are left out. */
    public static List<Placed> generate(List<Lesson> lessons, Settings settings, int seed, List<Placed> byHand) {
        var best = new Week(List.of(), lessons.size());
        var random = new Random(seed);
        for (var attempt = 0; attempt < ATTEMPTS && best.unplaced() > 0; attempt++) {
            var week = new Builder(settings, byHand).fill(inOrder(lessons, attempt == 0 ? null : random));
            if (week.unplaced() < best.unplaced()) {
                best = week;
            }
        }
        return best.placed();
    }

    /** Null when the lesson may be there among the others, else why not. */
    public static String clash(Placed candidate, List<Placed> others, Settings s) {
        var lesson = candidate.lesson();
        var staffNo = lesson.staffNo();
        var day = candidate.day();
        var period = candidate.period();
        if (day < 1 || day > s.days() || period < 1 || period > s.periods()) {
            return "outside the week";
        }
        if (others.stream().anyMatch(o -> o.at(day, period) && o.lesson().streamId().equals(lesson.streamId()))) {
            return "the stream already has a lesson then";
        }
        if (others.stream().anyMatch(o -> o.at(day, period) && o.lesson().staffNo().equals(staffNo))) {
            return staffNo + " already teaches then";
        }
        if (!s.available(staffNo, day, period)) {
            return staffNo + " is not available then";
        }
        var sameDay = others.stream().filter(o -> o.day() == day).map(Placed::lesson).toList();
        if (sameDay.stream().filter(o -> o.streamId().equals(lesson.streamId()) && o.subjectId().equals(lesson.subjectId())).count() >= s.maxSubjectPerDay()) {
            return "the subject is already at its daily limit";
        }
        return s.teacherMaxPerDay() > 0 && sameDay.stream().filter(o -> o.staffNo().equals(staffNo)).count() >= s.teacherMaxPerDay() ? staffNo + " is at the daily limit" : null;
    }

    private record Waiting(Lesson lesson, long weight, int noise) { }

    /** random: null for the plain order. */
    private static List<Lesson> inOrder(List<Lesson> lessons, Random random) {
        var ofTeacher = lessons.stream().collect(Collectors.groupingBy(Lesson::staffNo, Collectors.counting()));
        var ofStream = lessons.stream().collect(Collectors.groupingBy(Lesson::streamId, Collectors.counting()));
        return lessons.stream().map(l -> {
            var noise = random == null ? 0 : random.nextInt(1000);
            return new Waiting(l, ofTeacher.get(l.staffNo()) + ofStream.get(l.streamId()) + noise % 7, noise);
        }).toList().stream().sorted(Comparator.comparing(Waiting::weight).reversed().thenComparing(Waiting::noise)).map(Waiting::lesson).toList();
    }

    private static final class Builder {

        private final Settings s;
        private final List<Slot> slots;
        private final Set<Key> byHand = new HashSet<>();
        private final Map<Key, Lesson> ofStream = new LinkedHashMap<>();
        private final Map<Key, Lesson> ofTeacher = new HashMap<>();
        private final Map<Key, Integer> subjectOnDay = new HashMap<>();
        private final Map<Key, Integer> teacherOnDay = new HashMap<>();

        Builder(Settings settings, List<Placed> fixed) {
            s = settings;
            slots = IntStream.rangeClosed(1, s.days()).boxed().flatMap(d -> IntStream.rangeClosed(1, s.periods()).mapToObj(p -> new Slot(d, p))).toList();
            for (var f : fixed) {
                var slot = new Slot(f.day(), f.period());
                put(f.lesson(), slot);
                byHand.add(new Key(slot, f.lesson().streamId()));
            }
        }

        Week fill(List<Lesson> lessons) {
            var unplaced = 0;
            for (var lesson : lessons) {
                var slot = best(lesson);
                if (slot != null) {
                    put(lesson, slot);
                } else if (!makeRoom(lesson)) {
                    unplaced++;
                }
            }
            return new Week(ofStream.entrySet().stream().filter(e -> !byHand.contains(e.getKey())).map(e -> {
                var slot = (Slot) e.getKey().when();
                return new Placed(e.getValue(), slot.day(), slot.period());
            }).toList(), unplaced);
        }

        /** Fewest of the subject that day, then the teacher's lightest day, then the earliest; null when it fits nowhere. */
        private Slot best(Lesson l) {
            return slots.stream().filter(slot -> fits(l, slot)).min(Comparator.comparing(slot -> subjects(l, slot) * 100 + duties(l, slot) * 10 + slot.period())).orElse(null);
        }

        private static Key subject(Lesson l, Slot slot) { return new Key(slot.day(), List.of(l.streamId(), l.subjectId())); }

        private static Key teacher(Lesson l, Slot slot) { return new Key(slot.day(), l.staffNo()); }

        private int subjects(Lesson l, Slot slot) { return subjectOnDay.getOrDefault(subject(l, slot), 0); }

        private int duties(Lesson l, Slot slot) { return teacherOnDay.getOrDefault(teacher(l, slot), 0); }

        private boolean fits(Lesson l, Slot slot) {
            return !ofStream.containsKey(new Key(slot, l.streamId())) && !ofTeacher.containsKey(new Key(slot, l.staffNo())) && s.available(l.staffNo(), slot.day(), slot.period())
                && subjects(l, slot) < s.maxSubjectPerDay() && (s.teacherMaxPerDay() == 0 || duties(l, slot) < s.teacherMaxPerDay());
        }

        /** Moves the one lesson in the way (of the same stream or teacher) to another slot. */
        private boolean makeRoom(Lesson l) {
            for (var slot : slots) {
                var inTheWay = Stream.of(ofStream.get(new Key(slot, l.streamId())), ofTeacher.get(new Key(slot, l.staffNo()))).filter(Objects::nonNull).distinct().toList();
                if (inTheWay.size() == 1 && !byHand.contains(new Key(slot, inTheWay.getFirst().streamId())) && swapped(l, inTheWay.getFirst(), slot)) {
                    return true;
                }
            }
            return false;
        }

        private boolean swapped(Lesson in, Lesson out, Slot slot) {
            take(out, slot);
            if (fits(in, slot)) {
                put(in, slot);
                var elsewhere = best(out);
                if (elsewhere != null) {
                    put(out, elsewhere);
                    return true;
                }
                take(in, slot);
            }
            put(out, slot);
            return false;
        }

        private void put(Lesson l, Slot slot) {
            ofStream.put(new Key(slot, l.streamId()), l);
            ofTeacher.put(new Key(slot, l.staffNo()), l);
            subjectOnDay.merge(subject(l, slot), 1, Integer::sum);
            teacherOnDay.merge(teacher(l, slot), 1, Integer::sum);
        }

        private void take(Lesson l, Slot slot) {
            ofStream.remove(new Key(slot, l.streamId()));
            ofTeacher.remove(new Key(slot, l.staffNo()));
            subjectOnDay.merge(subject(l, slot), -1, Integer::sum);
            teacherOnDay.merge(teacher(l, slot), -1, Integer::sum);
        }
    }
}
