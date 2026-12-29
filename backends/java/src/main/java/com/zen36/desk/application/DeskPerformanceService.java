package com.zen36.desk.application;

import com.zen36.desk.application.DeskDtos.*;
import com.zen36.desk.domain.*;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.Store;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** How people do with their tickets, for performance reviews. */
@Service
@Transactional(readOnly = true)
public class DeskPerformanceService {

    public static final String PERMISSION = "desk.performance.view";

    private static final int LONGEST = 1100;
    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);
    private static final Comparator<StaffPerformanceDto> BEST_FIRST = Comparator.comparing(StaffPerformanceDto::onTimePercent, Comparator.nullsFirst(Comparator.naturalOrder())).reversed()
        .thenComparing(Comparator.comparing(StaffPerformanceDto::solved).reversed()).thenComparing(StaffPerformanceDto::person);

    private final Store store;
    private final DeskSetupService setup;
    private final UserDirectory users;

    DeskPerformanceService(Store store, DeskSetupService setup, UserDirectory users) {
        this.store = store;
        this.setup = setup;
        this.users = users;
    }

    public List<StaffPerformanceDto> rank(LocalDate from, LocalDate to) {
        if (from.getYear() < 1900 || to.getYear() > 9000 || to.isBefore(from) || ChronoUnit.DAYS.between(from, to) > LONGEST) {
            throw DeskErrors.invalid("Choose a first and a last day, at most three years apart.").toException();
        }
        var calendar = setup.calendar();
        var solved = store.list(Ticket.class, "select t from StaffTicket t where t.resolvedAt >= ?1 and t.resolvedAt < ?2", calendar.startOf(from), calendar.startOf(to.plusDays(1)))
            .stream().collect(Collectors.groupingBy(Ticket::getResolvedBy));
        var open = store.list(Ticket.class, "select t from StaffTicket t where t.assignedTo is not null and t.resolvedAt is null").stream().collect(Collectors.groupingBy(Ticket::getAssignedTo));
        var names = users.activeUsers().stream().collect(Collectors.toMap(u -> u.userName().toLowerCase(), UserDirectory.UserNameInfo::displayName));
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var rows = Stream.concat(solved.keySet().stream(), open.keySet().stream()).distinct()
            .map(p -> row(p, names.getOrDefault(p.toLowerCase(), p), solved.getOrDefault(p, List.of()), open.getOrDefault(p, List.of()), now)).sorted(BEST_FIRST).toList();
        return ranked(rows);
    }

    private static StaffPerformanceDto row(String person, String name, List<Ticket> solved, List<Ticket> open, OffsetDateTime now) {
        var late = late(solved, now);
        var onTime = solved.size() - late;
        return new StaffPerformanceDto(null, person, name, solved.size(), onTime, late,
            solved.isEmpty() ? null : HUNDRED.multiply(BigDecimal.valueOf(onTime)).divide(BigDecimal.valueOf(solved.size()), 1, RoundingMode.HALF_UP),
            hours(solved.stream().filter(t -> person.equals(t.getAnsweredBy()) && t.getAnswerMinutes() != null).map(Ticket::getAnswerMinutes).toList()),
            hours(solved.stream().map(t -> t.getResolveMinutes() == null ? 0 : t.getResolveMinutes()).toList()), solved.stream().mapToInt(Ticket::getReopenCount).sum(), open.size(), late(open, now));
    }

    private static int late(List<Ticket> tickets, OffsetDateTime now) { return (int) tickets.stream().filter(t -> t.isLate(now)).count(); }

    /** On average; null without any. */
    private static BigDecimal hours(List<Integer> minutes) {
        return minutes.isEmpty() ? null : BigDecimal.valueOf(minutes.stream().mapToLong(Integer::longValue).sum()).divide(BigDecimal.valueOf(60L * minutes.size()), 1, RoundingMode.HALF_UP);
    }

    /** Equal figures share a rank; nobody without a solved ticket has one. */
    private static List<StaffPerformanceDto> ranked(List<StaffPerformanceDto> rows) {
        var ranked = new ArrayList<StaffPerformanceDto>();
        for (var r : rows) {
            var before = ranked.isEmpty() ? null : ranked.getLast();
            var same = before != null && before.solved() == r.solved() && before.onTimePercent() != null && before.onTimePercent().equals(r.onTimePercent());
            var rank = r.solved() == 0 ? null : same ? before.rank() : Integer.valueOf(ranked.size() + 1);
            ranked.add(new StaffPerformanceDto(rank, r.person(), r.name(), r.solved(), r.onTime(), r.late(), r.onTimePercent(), r.answerHours(), r.solveHours(), r.reopened(), r.openNow(), r.lateNow()));
        }
        return ranked;
    }
}
