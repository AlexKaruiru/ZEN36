package com.zen36.desk.application;

import com.zen36.desk.domain.*;
import com.zen36.infrastructure.notifications.Notices;
import com.zen36.infrastructure.persistence.Store;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;

/** Who hears of which step. Nobody hears of what they did themselves. */
@Component
class DeskNotices implements Notices {

    private record Told(String kind, String user) { }

    private final Store store;

    DeskNotices(Store store) { this.store = store; }

    @Override
    public List<Notice> since(OffsetDateTime since) {
        var events = store.list(TicketEvent.class, "select e from StaffTicketEvent e join fetch e.parent t where e.doneAt >= ?1 and t.isDeleted = false order by e.doneAt", since);
        var news = new ArrayList<Notice>();
        for (var e : events) {
            var t = e.getParent();
            of(e, t, store.find(TicketCategory.class, t.getCategoryId()).getEscalateTo()).filter(told -> told.user() != null && !told.user().equalsIgnoreCase(e.getDoneBy()))
                .forEach(told -> news.add(new Notice(told.kind(), "desk:" + e.getId(), told.user().toLowerCase(), TicketService.USE, t.getNumber(), t.getTitle(), "/desk/tickets/" + t.getId(),
                    DeskDeadlines.ACTOR.equals(e.getDoneBy()) ? null : e.getDoneBy(), e.getNote())));
        }
        return news;
    }

    private static Stream<Told> of(TicketEvent e, Ticket t, String behind) {
        return switch (e.getKind()) {
            case Created -> Stream.of(e.getToValue() == null ? new Told("ticket.unassigned", behind) : new Told("ticket.assigned", e.getToValue()));
            case Assigned -> Stream.of(new Told("ticket.assigned", e.getToValue()));
            case Commented -> each("ticket.comment", t.getCreatedBy(), t.getAssignedTo());
            case AnswerLate -> Stream.of(new Told("ticket.answer_late", t.getAssignedTo() == null ? behind : t.getAssignedTo()));
            case Escalated -> each("ticket.escalated", behind, t.getAssignedTo());
            case Resolved -> Stream.of(new Told("ticket.resolved", t.getCreatedBy()));
            case Reopened -> Stream.of(new Told("ticket.reopened", t.getAssignedTo()));
            default -> Stream.empty();
        };
    }

    /** Once when both are the same person. */
    private static Stream<Told> each(String kind, String one, String other) { return one.equalsIgnoreCase(other) ? Stream.of(new Told(kind, one)) : Stream.of(new Told(kind, one), new Told(kind, other)); }
}
