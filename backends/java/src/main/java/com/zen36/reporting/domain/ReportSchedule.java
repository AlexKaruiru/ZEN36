package com.zen36.reporting.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Weekday;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;

/** Runs a report on a timetable (UTC) for its owner, with what the owner may see at that moment. */
@Entity
@Table(name = "report_schedules", schema = "rpt")
public class ReportSchedule extends AuditableEntity {

    private static final int LAST_DAY = 28;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "report_code", nullable = false, length = 100)
    private String reportCode;

    @Column(name = "format", nullable = false, length = 20)
    private String format;

    /** Raw values, resolved at each run, so "@prevMonthStart" moves with the calendar. */
    @JdbcTypeCode(SqlTypes.JSON)
    @Column(name = "parameters_json", nullable = false)
    private String parametersJson;

    @Enumerated(EnumType.STRING)
    @Column(name = "frequency", nullable = false, length = 20)
    private ScheduleFrequency frequency;

    @Column(name = "time_of_day_utc", nullable = false)
    private LocalTime timeOfDayUtc;

    @Enumerated(EnumType.STRING)
    @Column(name = "day_of_week", length = 20)
    private Weekday dayOfWeek;

    @Column(name = "day_of_month")
    private Integer dayOfMonth;

    @Column(name = "owner", nullable = false, length = 100)
    private String owner;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    @Column(name = "next_run_at", nullable = false)
    private OffsetDateTime nextRunAt;

    @Column(name = "last_run_at")
    private OffsetDateTime lastRunAt;

    @Column(name = "last_run_id")
    private UUID lastRunId;

    protected ReportSchedule() { }

    /** When it runs. day: for a weekly one; dayOfMonth: for a monthly one. */
    public record Timetable(ScheduleFrequency frequency, LocalTime timeOfDayUtc, Weekday day, Integer dayOfMonth) { }

    public ReportSchedule(String name, String reportCode, String format, String parametersJson, Timetable timetable, String owner, OffsetDateTime now) {
        this.reportCode = reportCode;
        this.format = format;
        this.owner = owner;
        this.isActive = true;
        change(name, parametersJson, timetable, now);
    }

    /** The report, the format and the owner stay: earlier runs belong to them. parametersJson: as typed, so that "@prevMonthStart" moves with the calendar. */
    public final void change(String newName, String newParametersJson, Timetable t, OffsetDateTime now) {
        if (newName == null || newName.isBlank() || newName.length() > 100) {
            throw ReportingErrors.scheduleInvalid("Name is required (at most 100 characters).").toException();
        }
        if (t.frequency() == ScheduleFrequency.Weekly && t.day() == null) {
            throw ReportingErrors.scheduleInvalid("A weekly schedule needs dayOfWeek.").toException();
        }
        if (t.frequency() == ScheduleFrequency.Monthly && (t.dayOfMonth() == null || t.dayOfMonth() < 1 || t.dayOfMonth() > LAST_DAY)) {
            throw ReportingErrors.scheduleInvalid("A monthly schedule needs dayOfMonth 1 to 28.").toException();
        }
        name = newName.strip();
        parametersJson = newParametersJson;
        frequency = t.frequency();
        timeOfDayUtc = t.timeOfDayUtc();
        dayOfWeek = frequency == ScheduleFrequency.Weekly ? t.day() : null;
        dayOfMonth = frequency == ScheduleFrequency.Monthly ? t.dayOfMonth() : null;
        nextRunAt = nextAfter(now);
    }

    /** The first moment after `after`. Those missed while the server was down are left out, not caught up. */
    public OffsetDateTime nextAfter(OffsetDateTime after) {
        var at = after.withOffsetSameInstant(ZoneOffset.UTC).toLocalDate().atTime(timeOfDayUtc).atOffset(ZoneOffset.UTC);
        while (!at.isAfter(after) || !runsOn(at.toLocalDate())) {
            at = at.plusDays(1);
        }
        return at;
    }

    private boolean runsOn(LocalDate day) {
        return switch (frequency) {
            case Daily -> true;
            case Weekly -> Weekday.of(day) == dayOfWeek;
            case Monthly -> day.getDayOfMonth() == dayOfMonth;
        };
    }

    public void setActive(boolean active, OffsetDateTime now) {
        if (active && !isActive) {
            nextRunAt = nextAfter(now);
        }
        isActive = active;
    }

    /** True once per due moment: whoever holds the lock takes it. */
    public boolean take(OffsetDateTime now) {
        if (!isActive || nextRunAt.isAfter(now)) {
            return false;
        }
        nextRunAt = nextAfter(now);
        return true;
    }

    public void ran(ReportRun run, OffsetDateTime at) {
        lastRunId = run.getId();
        lastRunAt = at;
    }

    public String getName() { return name; }

    public String getReportCode() { return reportCode; }

    public String getFormat() { return format; }

    public String getParametersJson() { return parametersJson; }

    public ScheduleFrequency getFrequency() { return frequency; }

    public LocalTime getTimeOfDayUtc() { return timeOfDayUtc; }

    public Weekday getDayOfWeek() { return dayOfWeek; }

    public Integer getDayOfMonth() { return dayOfMonth; }

    public String getOwner() { return owner; }

    public boolean isActive() { return isActive; }

    public OffsetDateTime getNextRunAt() { return nextRunAt; }

    public OffsetDateTime getLastRunAt() { return lastRunAt; }

    public UUID getLastRunId() { return lastRunId; }
}
