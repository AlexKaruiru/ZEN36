package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Checks;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** Fair turns: every slot takes the teachers who are there and had the fewest duties so far, those named first when equal. */
public final class DutyPlanner {

    private DutyPlanner() { }

    public record Teacher(String staffNo, String name) {

        public boolean unfit() { return EduErrors.unfitCode(staffNo, 20) || Checks.unfit(name, 150); }
    }

    public record Away(String staffNo, LocalDate from, LocalDate to) {

        private boolean during(DutyRoster.Slot slot) { return !from.isAfter(slot.to()) && !to.isBefore(slot.from()); }
    }

    /** earlier: duties each teacher already had. A slot may get fewer teachers than asked for. */
    public static Map<DutyRoster.Slot, List<Teacher>> plan(List<DutyRoster.Slot> slots, List<Teacher> pool, int perSlot, List<Away> away, Map<String, Long> earlier) {
        var duties = new HashMap<>(earlier);
        var plan = new LinkedHashMap<DutyRoster.Slot, List<Teacher>>();
        for (var slot : slots) {
            var picks = pool.stream().filter(t -> away.stream().noneMatch(a -> a.staffNo().equals(t.staffNo()) && a.during(slot)))
                .sorted(Comparator.comparing(t -> duties.getOrDefault(t.staffNo(), 0L))).limit(perSlot).toList(); // the sort keeps the order of the pool
            picks.forEach(t -> duties.merge(t.staffNo(), 1L, Long::sum));
            plan.put(slot, picks);
        }
        return plan;
    }
}
