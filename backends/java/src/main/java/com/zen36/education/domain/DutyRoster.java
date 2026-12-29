package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.time.temporal.TemporalAdjusters;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** Teachers on duty in a term: so many per school day or per week, in turns (fewest duties first) and without those who are away. */
@Entity
@Table(name = "duty_rosters", schema = "edu")
public class DutyRoster extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "start_date", nullable = false)
    private LocalDate startDate;

    @Column(name = "end_date", nullable = false)
    private LocalDate endDate;

    @Column(name = "teachers_per_slot", nullable = false)
    private int teachersPerSlot;

    @Enumerated(EnumType.STRING)
    @Column(name = "slot_length", nullable = false, length = 10)
    private DutySlotLength slotLength;

    protected DutyRoster() { }

    public record Slot(LocalDate from, LocalDate to) { }

    /** start and end: null for those of the term. */
    public DutyRoster(String code, String name, Term term, LocalDate start, LocalDate end, int teachersPerSlot, DutySlotLength slotLength) {
        this.code = checkedCode(code, 30, "Roster code");
        this.startDate = start == null ? term.getStartDate() : start;
        this.endDate = end == null ? term.getEndDate() : end;
        if (unfit(name, 100) || slotLength == null || teachersPerSlot < 1 || teachersPerSlot > 20 || startDate.isAfter(endDate) || !term.includes(startDate) || !term.includes(endDate)) {
            throw EduErrors.invalid("Roster: a name, 1-20 teachers per slot and dates inside the term.").toException();
        }
        this.name = name.strip();
        this.termId = term.getId();
        this.teachersPerSlot = teachersPerSlot;
        this.slotLength = slotLength;
    }

    /** From a day on: every school day (Monday to Friday), or every week (Monday to Sunday, cut off where the roster starts and ends). */
    public List<Slot> slots(LocalDate from) {
        var slots = new ArrayList<Slot>();
        for (var day = from.isBefore(startDate) ? startDate : from; !day.isAfter(endDate); day = day.plusDays(1)) {
            if (slotLength == DutySlotLength.Week) {
                var sunday = day.with(TemporalAdjusters.nextOrSame(DayOfWeek.SUNDAY));
                slots.add(new Slot(day, sunday.isBefore(endDate) ? sunday : endDate));
                day = sunday;
            } else if (day.getDayOfWeek().getValue() <= DayOfWeek.FRIDAY.getValue()) {
                slots.add(new Slot(day, day));
            }
        }
        return slots;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public UUID getTermId() { return termId; }

    public LocalDate getStartDate() { return startDate; }

    public LocalDate getEndDate() { return endDate; }

    public int getTeachersPerSlot() { return teachersPerSlot; }

    public DutySlotLength getSlotLength() { return slotLength; }
}
