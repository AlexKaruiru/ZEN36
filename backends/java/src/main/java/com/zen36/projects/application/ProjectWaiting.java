package com.zen36.projects.application;

import com.zen36.infrastructure.notifications.WaitingApprovals.Waiting;
import com.zen36.infrastructure.notifications.WaitingSource;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.projects.domain.Project;
import com.zen36.projects.domain.TimeEntry;
import com.zen36.projects.domain.TimeStatus;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Submitted time, one line per person and project: whoever approves does so by the week, not by the hour. */
@Component
class ProjectWaiting implements WaitingSource {

    private record Whose(UUID projectId, String person) { }

    private final Store store;

    ProjectWaiting(Store store) { this.store = store; }

    @Override
    @Transactional(readOnly = true)
    public List<Waiting> waiting(boolean mine) {
        var caller = CurrentUser.get();
        var time = store.list(TimeEntry.class, "select t from TimeEntry t where t.status = ?1", TimeStatus.Submitted).stream()
            .filter(t -> t.getPerson().equalsIgnoreCase(caller.userName()) == mine).collect(Collectors.groupingBy(t -> new Whose(t.getProjectId(), t.getPerson())));
        var waiting = new ArrayList<Waiting>();
        time.forEach((whose, entries) -> {
            var p = store.find(Project.class, whose.projectId());
            if (mine || caller.seesUnit(p.getBranch()) && ProjectService.manages(p)) {
                waiting.add(new Waiting("prj.time", p.getCode(), p.getName(), null, null, mine ? "/projects/time" : "/projects/approvals", whose.person(),
                    entries.stream().map(TimeEntry::changedAt).min(Comparator.naturalOrder()).orElseThrow()));
            }
        });
        return waiting;
    }
}
