package com.zen36.desk.application;

import com.zen36.desk.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Background: what became late is noted and escalated; what was solved long ago is closed. */
@Service
@Transactional
public class DeskDeadlines {

    public static final String ACTOR = "system:desk";

    private static final int AT_ONCE = 200;

    private final Store store;
    private final DeskSetupService setup;
    private final Live<DeskOptions> options;

    DeskDeadlines(Store store, DeskSetupService setup, Live<DeskOptions> options) {
        this.store = store;
        this.setup = setup;
        this.options = options;
    }

    public void run() {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var days = options.get().autoCloseDays();
        var solvedBefore = days > 0 ? now.minusDays(days) : OffsetDateTime.of(LocalDate.EPOCH, LocalTime.MIN, ZoneOffset.UTC);
        var due = store.top(UUID.class, AT_ONCE, "select t.id from StaffTicket t where (t.resolvedAt is null and ((t.answeredAt is null and t.answerLateAt is null and t.answerBy <= ?1)"
            + " or (t.escalatedAt is null and t.dueAt <= ?1))) or (t.status = ?2 and t.stageSince <= ?3) order by t.dueAt", now, TicketStatus.Resolved, solvedBefore);
        if (due.isEmpty()) {
            return;
        }
        var stages = setup.orderedStages();
        var calendar = setup.calendar();
        // Locked and read again: someone may work on one of them just now.
        for (var t : store.lockAll(Ticket.class, due)) {
            if (t.isDeleted()) {
                continue;
            }
            if (t.getStatus() != TicketStatus.Resolved) {
                t.checkDeadlines(store.find(TicketCategory.class, t.getCategoryId()).getEscalateTo(), ACTOR, now);
            } else if (!t.getStageSince().isAfter(solvedBefore)) {
                t.move(TicketService.stageOf(t, stages), TicketService.first(stages, StageKind.Closed), null, ACTOR, now, calendar);
            }
        }
        store.flush();
    }
}
