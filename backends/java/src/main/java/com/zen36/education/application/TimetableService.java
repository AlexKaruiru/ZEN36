package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Class timetables: what each stream needs, a week without clashes, moves by hand, and cover for teachers who are away. */
@Service
@Transactional
public class TimetableService {

    private static final String MANAGE = "edu.timetable.manage";
    private static final int MOST_COVER_DAYS = 63;

    private final Store store;
    private final SchoolRecords records;

    TimetableService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    /** What to show of a week; null for everything. */
    public record Filter(String stream, String grade, String department, String staffNo, Integer day, Integer period) {

        static final Filter NONE = new Filter(null, null, null, null, null, null);

        private boolean shows(TimetableLesson l, ClassStream s, Grade g, Subject subject) {
            return (stream == null || s.getCode().equals(code(stream))) && (grade == null || g.getCode().equals(code(grade))) && (staffNo == null || l.getStaffNo().equals(code(staffNo)))
                && (department == null || department.strip().equalsIgnoreCase(subject.getDepartment())) && (day == null || l.getDay() == day) && (period == null || l.getPeriod() == period);
        }
    }

    private Timetable timetable(String code) { return found(records.find(Timetable.class, code), "Timetable", code); }

    private Timetable locked(String code) { return store.lock(Timetable.class, timetable(code).getId()); }

    /** Drafts only for those who make timetables. */
    private Timetable visible(String code) {
        var t = timetable(code);
        if (!t.isPublished() && !CurrentUser.get().has(MANAGE)) {
            throw EduErrors.notPublished(t.getCode()).toException();
        }
        return t;
    }

    private <T> List<T> of(Timetable t, Class<T> type) { return store.list(type, "select x from " + type.getSimpleName() + " x where x.timetableId = ?1 order by x.id", t.getId()); }

    @Transactional(readOnly = true)
    public List<TimetableSummaryDto> list() {
        var drafts = CurrentUser.get().has(MANAGE);
        var terms = records.all(Term.class);
        return store.list(Timetable.class, "select t from Timetable t join Term x on x.id = t.termId order by x.startDate desc, t.code").stream().filter(t -> drafts || t.isPublished())
            .map(t -> new TimetableSummaryDto(t.getCode(), t.getName(), terms.get(t.getTermId()).getCode(), t.isPublished(), of(t, TimetableLesson.class).size(),
                of(t, TimetableRequirement.class).stream().mapToInt(TimetableRequirement::getLessonsPerWeek).sum())).toList();
    }

    /** With a first week, or empty to build by hand (autoGenerate false; it may then go without requirements). */
    public TimetableDto create(CreateTimetableRequest r) {
        var term = records.term(r.termCode());
        var t = new Timetable(r.code(), r.name(), term, r.daysPerWeek(), r.periodsPerDay(), r.maxSubjectPerDay(), r.teacherMaxPerDay());
        if (records.find(Timetable.class, t.getCode()) != null) {
            throw EduErrors.exists("Timetable", t.getCode()).toException();
        }
        var problems = new ArrayList<String>();
        var requirements = requirements(t, orNone(r.requirements()), problems);
        var unavailable = orNone(r.unavailable()).stream().map(u -> new TimetableGenerator.Busy(code(u.staffNo()), u.day(), u.period())).toList();
        if (unavailable.stream().anyMatch(u -> u.day() < 1 || u.day() > t.getDaysPerWeek() || u.period() != null && (u.period() < 1 || u.period() > t.getPeriodsPerDay()))) {
            problems.add("Unavailable times must be inside the week");
        }
        var generate = !Boolean.FALSE.equals(r.autoGenerate());
        if (problems.isEmpty() && requirements.isEmpty() && generate) {
            problems.add("At least one lesson requirement.");
        }
        if (!problems.isEmpty()) {
            throw EduErrors.invalid(String.join("; ", problems)).toException();
        }
        store.add(t);
        store.flushOr(EduErrors.exists("Timetable", t.getCode()));
        requirements.forEach(store::add);
        unavailable.forEach(u -> store.add(new TeacherUnavailability(t.getId(), u)));
        store.flush();
        if (generate) {
            fill(t, 1, false);
        }
        return dto(t, Filter.NONE);
    }

    private List<TimetableRequirement> requirements(Timetable t, List<RequirementInput> wanted, List<String> problems) {
        var teachers = records.teachers(t.getYear());
        var lessons = new LinkedHashMap<ClassStream, Integer>();
        var requirements = new ArrayList<TimetableRequirement>();
        for (var r : wanted) {
            var stream = records.find(ClassStream.class, r.streamCode());
            var subject = records.find(Subject.class, r.subjectCode());
            if (stream == null || subject == null) {
                problems.add(r.streamCode() + "/" + r.subjectCode() + ": unknown stream or subject");
            } else if (r.lessonsPerWeek() < 1 || r.lessonsPerWeek() > 40
                || requirements.stream().anyMatch(x -> x.getStreamId().equals(stream.getId()) && x.getSubjectId().equals(subject.getId()))) {
                problems.add(stream.getCode() + "/" + subject.getCode() + ": 1-40 lessons a week, once per stream and subject");
            } else if (SchoolRecords.teacherOf(teachers, stream.getId(), subject.getId()) == null) {
                problems.add(stream.getCode() + "/" + subject.getCode() + ": no teacher assigned for " + t.getYear());
            } else {
                requirements.add(new TimetableRequirement(t.getId(), stream.getId(), subject.getId(), r.lessonsPerWeek()));
                lessons.merge(stream, r.lessonsPerWeek(), Integer::sum);
            }
        }
        lessons.forEach((stream, count) -> {
            if (count > t.slots()) {
                problems.add(stream.getCode() + ": " + count + " lessons do not fit in " + t.slots() + " periods");
            }
        });
        return requirements;
    }

    @Transactional(readOnly = true)
    public TimetableDto get(String code, Filter filter) { return dto(visible(code), filter); }

    /** Another seed gives another week. keepExisting: the lessons there stay, only the missing ones are added. */
    public TimetableDto generate(String code, GenerateTimetableRequest r) {
        var t = locked(code);
        if (t.isPublished()) {
            throw EduErrors.timetablePublished(t.getCode()).toException();
        }
        fill(t, r.seed() == null ? 1 : r.seed(), r.keepExisting());
        return dto(t, Filter.NONE);
    }

    private void fill(Timetable t, int seed, boolean keepExisting) {
        var teachers = records.teachers(t.getYear());
        var names = teachers.stream().collect(Collectors.toMap(TeachingAssignment::getStaffNo, TeachingAssignment::getTeacherName, (a, b) -> a));
        var missing = new ArrayList<TimetableGenerator.Lesson>();
        for (var r : of(t, TimetableRequirement.class)) {
            missing.addAll(Collections.nCopies(r.getLessonsPerWeek(), new TimetableGenerator.Lesson(r.getStreamId(), r.getSubjectId(), staffNo(teachers, r))));
        }
        var current = of(t, TimetableLesson.class);
        var keep = keepExisting ? current.stream().map(TimetableLesson::placed).toList() : List.<TimetableGenerator.Placed>of();
        for (var k : keep) { // placed already
            missing.stream().filter(l -> l.streamId().equals(k.lesson().streamId()) && l.subjectId().equals(k.lesson().subjectId())).findFirst().ifPresent(missing::remove);
        }
        if (!keepExisting) {
            current.forEach(store::remove);
            store.flush();
        }
        TimetableGenerator.generate(missing, settings(t), seed, keep).forEach(p -> store.add(new TimetableLesson(t.getId(), p, names.getOrDefault(p.lesson().staffNo(), "?"))));
        store.flush();
    }

    /** "?" when nobody teaches it any more. */
    private static String staffNo(List<TeachingAssignment> teachers, TimetableRequirement r) {
        var teacher = SchoolRecords.teacherOf(teachers, r.getStreamId(), r.getSubjectId());
        return teacher == null ? "?" : teacher.getStaffNo();
    }

    private TimetableGenerator.Settings settings(Timetable t) {
        return new TimetableGenerator.Settings(t.getDaysPerWeek(), t.getPeriodsPerDay(), t.getMaxSubjectPerDay(), t.getTeacherMaxPerDay(),
            of(t, TeacherUnavailability.class).stream().map(TeacherUnavailability::busy).collect(Collectors.toSet()));
    }

    /** To another slot of the stream; a lesson there takes its place. */
    public TimetableDto move(String code, MoveLessonRequest r) {
        var t = locked(code);
        var stream = records.anyStream(r.streamCode());
        var lessons = of(t, TimetableLesson.class);
        var moving = found(at(lessons, stream, r.day(), r.period()), "Lesson", stream.getCode() + " day " + r.day() + " period " + r.period());
        var other = at(lessons, stream, r.toDay(), r.toPeriod());
        var settings = settings(t);
        var rest = lessons.stream().filter(l -> l != moving && l != other).map(TimetableLesson::placed).collect(Collectors.toCollection(ArrayList::new));
        var there = new TimetableGenerator.Placed(moving.placed().lesson(), r.toDay(), r.toPeriod());
        refuse("move", TimetableGenerator.clash(there, rest, settings));
        if (other != null && other != moving) {
            var back = new TimetableGenerator.Placed(other.placed().lesson(), r.day(), r.period());
            rest.add(there);
            refuse("move", TimetableGenerator.clash(back, rest, settings));
            store.remove(other); // out of the way first: a stream has one lesson in a slot
            store.flush();
            moving.moveTo(r.toDay(), r.toPeriod());
            store.flush();
            store.add(new TimetableLesson(t.getId(), back, other.getTeacherName()));
        }
        moving.moveTo(r.toDay(), r.toPeriod());
        store.flush();
        return dto(t, Filter.NONE);
    }

    private static TimetableLesson at(List<TimetableLesson> lessons, ClassStream stream, int day, int period) {
        return lessons.stream().filter(l -> l.getStreamId().equals(stream.getId()) && l.getDay() == day && l.getPeriod() == period).findFirst().orElse(null);
    }

    private static void refuse(String what, String clash) {
        if (clash != null) {
            throw EduErrors.invalid("Cannot " + what + ": " + clash + ".").toException();
        }
    }

    /** One lesson by hand; without a staff number: the teacher of the subject in that stream. */
    public TimetableDto addLesson(String code, AddLessonRequest r) {
        var t = locked(code);
        var stream = records.find(ClassStream.class, r.streamCode());
        var subject = records.find(Subject.class, r.subjectCode());
        if (stream == null || subject == null) {
            throw EduErrors.notFound("Stream or subject", r.streamCode() + "/" + r.subjectCode()).toException();
        }
        var teachers = records.teachers(t.getYear());
        var teacher = r.staffNo() == null ? SchoolRecords.teacherOf(teachers, stream.getId(), subject.getId())
            : teachers.stream().filter(a -> a.getStaffNo().equals(code(r.staffNo()))).findFirst().orElse(null);
        if (teacher == null) {
            throw EduErrors.invalid("No teacher for " + subject.getCode() + " in " + stream.getCode() + " (" + t.getYear() + "): assign one first or give a staff number of a teacher on staff.")
                .toException();
        }
        var placed = new TimetableGenerator.Placed(new TimetableGenerator.Lesson(stream.getId(), subject.getId(), teacher.getStaffNo()), r.day(), r.period());
        refuse("place", TimetableGenerator.clash(placed, of(t, TimetableLesson.class).stream().map(TimetableLesson::placed).toList(), settings(t)));
        store.add(new TimetableLesson(t.getId(), placed, teacher.getTeacherName()));
        store.flush();
        return dto(t, Filter.NONE);
    }

    public TimetableDto removeLesson(String code, String streamCode, int day, int period) {
        var t = locked(code);
        var stream = records.find(ClassStream.class, streamCode);
        store.remove(found(stream == null ? null : at(of(t, TimetableLesson.class), stream, day, period), "Lesson", streamCode + " day " + day + " period " + period));
        store.flush();
        return dto(t, Filter.NONE);
    }

    public TimetableDto publish(String code) {
        var t = locked(code);
        t.publish(SchoolRecords.now());
        store.flush();
        return dto(t, Filter.NONE);
    }

    /** A draft. */
    public void remove(String code) {
        var t = locked(code);
        if (t.isPublished()) {
            throw EduErrors.inUse("Timetable " + t.getCode() + " is published").toException();
        }
        for (var part : List.of(LessonCover.class, TimetableLesson.class, TimetableRequirement.class, TeacherUnavailability.class)) {
            of(t, part).forEach(store::remove);
        }
        store.flush();
        store.remove(t);
        store.flush();
    }

    /** The signed-in teacher's own week and, for a date, what they cover and who covers for them. */
    @Transactional(readOnly = true)
    public MyTimetableDto mine(String code, LocalDate date) {
        var t = visible(code);
        var me = found(records.teachers(t.getYear()).stream().filter(a -> a.isUser(CurrentUser.userName())).findFirst().orElse(null), "Teacher",
            "with sign-in '" + CurrentUser.userName() + "' in " + t.getYear()).getStaffNo();
        var name = records.teachers(t.getYear()).stream().filter(a -> a.getStaffNo().equals(me)).findFirst().orElseThrow().getTeacherName();
        var covers = date == null ? List.<CoverDto>of() : covers(t.getCode(), date);
        return new MyTimetableDto(t.getCode(), me, name, dto(t, new Filter(null, null, null, me, null, null)).lessons(), date,
            covers.stream().filter(c -> me.equals(c.coverStaffNo())).toList(), covers.stream().filter(c -> c.absentStaffNo().equals(me)).toList());
    }

    /** The lessons of a teacher who is away, each to somebody free then: who teaches the subject first, then who covers least. Replaces the cover for that teacher on those days. */
    public List<CoverDto> planCover(String code, CoverRequest r) {
        var t = locked(code);
        if (r.to().isBefore(r.from()) || r.from().plusDays(MOST_COVER_DAYS).compareTo(r.to()) <= 0) {
            throw EduErrors.invalid("Cover for 1 to 63 days, From on or before To.").toException();
        }
        var absent = code(r.staffNo());
        var covers = new ArrayList<>(store.list(LessonCover.class, "select c from LessonCover c where c.timetableId = ?1 and c.date between ?2 and ?3 order by c.id", t.getId(), r.from(), r.to()));
        covers.stream().filter(c -> c.getAbsentStaffNo().equals(absent)).forEach(store::remove);
        store.flush();
        covers.removeIf(c -> c.getAbsentStaffNo().equals(absent));
        var teachers = records.teachers(t.getYear());
        var lessons = of(t, TimetableLesson.class);
        var settings = settings(t);
        var added = new ArrayList<LessonCover>();
        for (var date = r.from(); !date.isAfter(r.to()); date = date.plusDays(1)) {
            var day = date;
            for (var lesson : lessons.stream().filter(l -> l.getStaffNo().equals(absent) && l.getDay() == day.getDayOfWeek().getValue()).sorted(Comparator.comparing(TimetableLesson::getPeriod))
                .toList()) {
                var free = teachers.stream().filter(a -> !a.getStaffNo().equals(absent) && isFree(a.getStaffNo(), day, lesson, lessons, settings, covers))
                    .min(Comparator.comparing((TeachingAssignment a) -> teachers.stream().noneMatch(x -> x.getStaffNo().equals(a.getStaffNo()) && lesson.getSubjectId().equals(x.getSubjectId())))
                        .thenComparing(a -> covers.stream().filter(c -> a.getStaffNo().equals(c.getCoverStaffNo())).count()).thenComparing(TeachingAssignment::getStaffNo)).orElse(null);
                var cover = new LessonCover(day, lesson, free == null ? null : free.getStaffNo(), free == null ? null : free.getTeacherName());
                store.add(cover);
                covers.add(cover);
                added.add(cover);
            }
        }
        store.flush();
        return dtos(added);
    }

    /** Not teaching then, not away that day, available, and covering nobody else. */
    private static boolean isFree(String staffNo, LocalDate date, TimetableLesson lesson, List<TimetableLesson> lessons, TimetableGenerator.Settings settings, List<LessonCover> covers) {
        return settings.available(staffNo, lesson.getDay(), lesson.getPeriod())
            && lessons.stream().noneMatch(l -> l.getDay() == lesson.getDay() && l.getPeriod() == lesson.getPeriod() && l.getStaffNo().equals(staffNo))
            && covers.stream().noneMatch(c -> c.getDate().equals(date) && (c.getAbsentStaffNo().equals(staffNo) || c.getPeriod() == lesson.getPeriod() && staffNo.equals(c.getCoverStaffNo())));
    }

    @Transactional(readOnly = true)
    public List<CoverDto> covers(String code, LocalDate date) {
        return dtos(store.list(LessonCover.class, "select c from LessonCover c where c.timetableId = ?1 and c.date = ?2", timetable(code).getId(), date));
    }

    private List<CoverDto> dtos(List<LessonCover> covers) {
        var streams = records.all(ClassStream.class);
        var subjects = records.all(Subject.class);
        return covers.stream().map(c -> new CoverDto(c.getDate(), c.getPeriod(), streams.get(c.getStreamId()).getCode(), subjects.get(c.getSubjectId()).getCode(), c.getAbsentStaffNo(),
            c.getCoverStaffNo(), c.getCoverName())).sorted(Comparator.comparing(CoverDto::date).thenComparing(CoverDto::period).thenComparing(CoverDto::streamCode)).toList();
    }

    /** Not placed: what is required less the lessons there, generated or by hand. */
    private TimetableDto dto(Timetable t, Filter filter) {
        var streams = records.all(ClassStream.class);
        var grades = records.all(Grade.class);
        var subjects = records.all(Subject.class);
        var all = of(t, TimetableLesson.class);
        var lessons = all.stream().filter(l -> filter.shows(l, streams.get(l.getStreamId()), grades.get(streams.get(l.getStreamId()).getGradeId()), subjects.get(l.getSubjectId())))
            .map(l -> new LessonDto(l.getDay(), l.getPeriod(), streams.get(l.getStreamId()).getCode(), subjects.get(l.getSubjectId()).getCode(), l.getStaffNo(), l.getTeacherName()))
            .sorted(Comparator.comparing(LessonDto::streamCode).thenComparing(LessonDto::day).thenComparing(LessonDto::period)).toList();
        var required = of(t, TimetableRequirement.class);
        var teachers = records.teachers(t.getYear());
        var unplaced = required.stream().map(r -> new UnplacedDto(streams.get(r.getStreamId()).getCode(), subjects.get(r.getSubjectId()).getCode(), staffNo(teachers, r),
                r.getLessonsPerWeek() - (int) all.stream().filter(l -> l.getStreamId().equals(r.getStreamId()) && l.getSubjectId().equals(r.getSubjectId())).count()))
            .filter(u -> u.lessons() > 0).sorted(Comparator.comparing(UnplacedDto::streamCode).thenComparing(UnplacedDto::subjectCode)).toList();
        return new TimetableDto(t.getCode(), t.getName(), store.find(Term.class, t.getTermId()).getCode(), t.getDaysPerWeek(), t.getPeriodsPerDay(), t.getMaxSubjectPerDay(), t.getTeacherMaxPerDay(),
            t.isPublished(), required.stream().map(r -> new RequirementInput(streams.get(r.getStreamId()).getCode(), subjects.get(r.getSubjectId()).getCode(), r.getLessonsPerWeek()))
                .sorted(Comparator.comparing(RequirementInput::streamCode).thenComparing(RequirementInput::subjectCode)).toList(),
            of(t, TeacherUnavailability.class).stream().map(u -> new UnavailableInput(u.getStaffNo(), u.getDay(), u.getPeriod())).toList(), lessons, unplaced);
    }
}
