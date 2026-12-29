package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.Store;
import java.util.Comparator;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Objects;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** The working week and the public holidays: leave and attendance both count with them. */
@Service
@Transactional
public class WorkWeekService {

    private static final int MAX_HOLIDAYS = 500;

    private final Store store;

    WorkWeekService(Store store) { this.store = store; }

    WorkCalendar calendar() { return new WorkCalendar(days(), holidays()); }

    private List<WorkDay> days() { return store.list(WorkDay.class, "select d from WorkDay d"); }

    private List<Holiday> holidays() { return store.list(Holiday.class, "select h from Holiday h order by h.date"); }

    /** Monday first. */
    @Transactional(readOnly = true)
    public WorkWeekDto get() {
        return new WorkWeekDto(days().stream().sorted(Comparator.comparing(d -> (d.getDay().ordinal() + 6) % 7)).map(d -> new WorkDayDto(d.getDay(), d.getFromTime(), d.getToTime())).toList(),
            holidays().stream().map(HolidayDto::of).toList());
    }

    /** The whole week and all holidays, as they shall be. Leave already entered keeps its number of days. */
    public WorkWeekDto set(WorkWeekDto r) {
        if (r.days() == null || r.days().size() != 7 || r.days().stream().map(WorkDayDto::day).filter(Objects::nonNull).distinct().count() != 7 || r.days().stream().allMatch(d -> d.from() == null)) {
            throw HrErrors.invalid("Give each day of the week once, with working hours on at least one.").toException();
        }
        if (r.holidays() == null || r.holidays().size() > MAX_HOLIDAYS || r.holidays().stream().map(HolidayDto::date).filter(Objects::nonNull).distinct().count() != r.holidays().size()) {
            throw HrErrors.invalid("A holiday is in the list twice, or there are more than 500.").toException();
        }
        var days = days().stream().collect(Collectors.toMap(WorkDay::getDay, Function.identity()));
        r.days().forEach(d -> days.get(d.day()).set(d.from(), d.to()));
        var wanted = r.holidays().stream().map(h -> new HolidayDto(h.date(), clean(h.name()), h.everyYear())).collect(Collectors.toCollection(LinkedHashSet::new));
        for (var old : holidays()) {
            if (!wanted.remove(HolidayDto.of(old))) {
                store.remove(old);
            }
        }
        wanted.forEach(h -> store.add(Holiday.create(h.date(), h.name(), h.everyYear())));
        store.flush();
        return get();
    }
}
