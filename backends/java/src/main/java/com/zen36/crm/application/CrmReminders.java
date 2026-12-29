package com.zen36.crm.application;

import com.zen36.crm.domain.Activity;
import com.zen36.crm.domain.Ticket;
import com.zen36.crm.domain.TicketStatus;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Activities on their day, and customer tickets past their time (whoever has the ticket; without one, everyone who handles tickets). */
@Component
class CrmReminders implements Reminders {

    private static final int DAYS_AFTER = 31;

    private final Store store;

    CrmReminders(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        var now = OffsetDateTime.now(ZoneOffset.UTC);
        var due = new ArrayList<Reminder>();
        store.list(Activity.class, "select a from Activity a where a.doneOn is null and a.assignedTo is not null and a.dueOn between ?1 and ?2 order by a.dueOn", today.minusDays(DAYS_AFTER), today)
            .forEach(a -> due.add(new Reminder("crm.activity", a.getId().toString(), "", a.getSubject(), a.getDueOn(), "/crm/activities", "crm.activities.manage", a.getAssignedTo())));
        store.list(Ticket.class, "select t from Ticket t where t.status in ?1 and t.dueAt between ?2 and ?3 order by t.dueAt", List.of(TicketStatus.Open, TicketStatus.InProgress),
            now.minusDays(DAYS_AFTER), now).forEach(t -> due.add(new Reminder("crm.ticket", t.getId().toString(), t.getNumber(), t.getSubject(),
                BusinessTime.dayOf(t.getDueAt()), "/crm/tickets/" + t.getId(), "crm.tickets.manage", t.getAssignedTo())));
        return due;
    }
}
