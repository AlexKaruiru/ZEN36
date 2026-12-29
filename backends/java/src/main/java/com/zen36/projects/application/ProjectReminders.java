package com.zen36.projects.application;

import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.projects.domain.Milestone;
import com.zen36.projects.domain.MilestoneStatus;
import com.zen36.projects.domain.ProjectStatus;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.util.List;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.util.UriUtils;

/** Milestones not reached yet, for the project's manager: from a week before until a month after. */
@Component
class ProjectReminders implements Reminders {

    private static final int DAYS_BEFORE = 7;
    private static final int DAYS_AFTER = 31;

    private final Store store;

    ProjectReminders(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<Reminder> due(LocalDate today) {
        return store.list(Milestone.class, "select m from Milestone m join fetch m.parent p where p.status = ?1 and m.status = ?2 and m.dueDate between ?3 and ?4 order by m.dueDate", ProjectStatus.Active,
            MilestoneStatus.Pending, today.minusDays(DAYS_AFTER), today.plusDays(DAYS_BEFORE)).stream().map(m -> new Reminder("prj.milestone", m.getId().toString(), m.getParent().getCode(),
                m.getName(), m.getDueDate(), "/projects/" + UriUtils.encodePathSegment(m.getParent().getCode(), StandardCharsets.UTF_8), "prj.projects.view", m.getParent().getManager())).toList();
    }
}
