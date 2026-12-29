package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** A weekly class timetable for a term: days a week times periods a day. How many lessons each stream has of a subject comes from the requirements, the teachers from the
 * year's assignments. Publishing makes it the one in use. */
@Entity
@Table(name = "timetables", schema = "edu")
public class Timetable extends AuditableEntity {

    private static final int MOST_PERIODS = 14;

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "days_per_week", nullable = false)
    private int daysPerWeek;

    @Column(name = "periods_per_day", nullable = false)
    private int periodsPerDay;

    /** Most lessons of one subject a stream has in a day (spreads subjects over the week). */
    @Column(name = "max_subject_per_day", nullable = false)
    private int maxSubjectPerDay;

    /** Most lessons a teacher teaches in a day; 0 = no limit. */
    @Column(name = "teacher_max_per_day", nullable = false)
    private int teacherMaxPerDay;

    @Column(name = "published_at")
    private OffsetDateTime publishedAt;

    protected Timetable() { }

    public Timetable(String code, String name, Term term, int daysPerWeek, int periodsPerDay, int maxSubjectPerDay, int teacherMaxPerDay) {
        this.code = checkedCode(code, 30, "Timetable code");
        if (unfit(name, 100) || daysPerWeek < 1 || daysPerWeek > 6 || periodsPerDay < 1 || periodsPerDay > MOST_PERIODS || maxSubjectPerDay < 1 || maxSubjectPerDay > MOST_PERIODS
            || teacherMaxPerDay < 0 || teacherMaxPerDay > MOST_PERIODS) {
            throw EduErrors.invalid("Timetable: a name, 1-6 days, 1-14 periods a day, 1-14 lessons of a subject a day, teacher limit 0-14 a day.").toException();
        }
        this.name = name.strip();
        this.termId = term.getId();
        this.year = term.getYear();
        this.daysPerWeek = daysPerWeek;
        this.periodsPerDay = periodsPerDay;
        this.maxSubjectPerDay = maxSubjectPerDay;
        this.teacherMaxPerDay = teacherMaxPerDay;
    }

    public void publish(OffsetDateTime at) { publishedAt = at; }

    public boolean isPublished() { return publishedAt != null; }

    public int slots() { return daysPerWeek * periodsPerDay; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public UUID getTermId() { return termId; }

    public int getYear() { return year; }

    public int getDaysPerWeek() { return daysPerWeek; }

    public int getPeriodsPerDay() { return periodsPerDay; }

    public int getMaxSubjectPerDay() { return maxSubjectPerDay; }

    public int getTeacherMaxPerDay() { return teacherMaxPerDay; }

    public OffsetDateTime getPublishedAt() { return publishedAt; }
}
