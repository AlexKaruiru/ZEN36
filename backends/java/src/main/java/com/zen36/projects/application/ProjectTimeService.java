package com.zen36.projects.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.projects.application.ProjectDtos.*;
import com.zen36.projects.domain.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Timesheets: log, submit, approve (project manager or approver, never one's own), reject, delete drafts. */
@Service
@Transactional
public class ProjectTimeService {

    private static final BigDecimal DAY = BigDecimal.valueOf(24);

    private final Store store;
    private final ProjectService projects;

    ProjectTimeService(Store store, ProjectService projects) {
        this.store = store;
        this.projects = projects;
    }

    private static boolean isMe(String person) { return CurrentUser.userName().equalsIgnoreCase(person); }

    public TimeEntryDto log(LogTimeRequest r) {
        var p = projects.project(r.projectCode());
        var person = clean(r.person()) == null ? CurrentUser.userName() : clean(r.person());
        if (!isMe(person) && !ProjectService.manages(p)) {
            throw PrjErrors.notAllowed("Only the project manager or an approver logs time for someone else.").toException();
        }
        var task = ProjectService.workTask(p, r.taskCode());
        var member = ProjectService.found(p.member(person), PrjErrors.rule("not_member", person + " is not on the team of project " + p.getCode() + "."));
        if (r.date().isAfter(ProjectService.today()) || r.date().isBefore(p.getStartDate())) {
            throw PrjErrors.invalid("Time is logged from the project start up to today.").toException();
        }
        var entry = TimeEntry.create(p, task, member, r.date(), r.hours(), r.description(), !Boolean.FALSE.equals(r.billable()));
        var day = ProjectService.sum(store.list(TimeEntry.class, "select t from TimeEntry t where t.person = ?1 and t.workDate = ?2 and t.status <> ?3", member.getUserName(), r.date(),
            TimeStatus.Rejected).stream().map(TimeEntry::getHours));
        if (day.add(r.hours()).compareTo(DAY) > 0) {
            throw PrjErrors.rule("day_full", member.getUserName() + " already has " + day.toPlainString() + " hours on " + r.date() + ".").toException();
        }
        store.add(entry);
        store.flush();
        return dto(entry, p);
    }

    /** The active projects the signed-in user is on (or manages), with their open tasks. */
    @Transactional(readOnly = true)
    public List<TimeProjectDto> timeProjects() {
        return projects.visible(List.of(ProjectStatus.Active)).stream().filter(p -> !p.getMembers().isEmpty() && (ProjectService.manages(p) || p.member(CurrentUser.userName()) != null))
            .map(p -> new TimeProjectDto(p.getCode(), p.getName(), p.getStartDate(), p.getBilling() == BillingMethod.TimeAndMaterials,
                p.getTasks().stream().filter(t -> !t.isClosed()).sorted(Comparator.comparing(ProjectTask::getCode)).map(t -> new ProjectChoiceDto(t.getCode(), t.getName())).toList(),
                p.getMembers().stream().map(ProjectMember::getUserName).filter(m -> ProjectService.manages(p) || isMe(m)).sorted().toList())).toList();
    }

    /** The user's own time, and everyone's on projects they run or may open. */
    @Transactional(readOnly = true)
    public List<TimeEntryDto> time(String projectCode, String person, TimeStatus status, LocalDate from, LocalDate to) {
        var visible = projects.visible(List.of(ProjectStatus.values())).stream().filter(p -> projectCode == null || p.getCode().equals(code(projectCode)))
            .collect(Collectors.toMap(Project::getId, p -> p));
        var who = clean(person);
        return store.list(TimeEntry.class, "select t from TimeEntry t where t.workDate between ?1 and ?2 and t.status in ?3 and t.projectId in ?4 order by t.workDate, t.person, t.createdAt", from, to,
            status == null ? List.of(TimeStatus.values()) : List.of(status), visible.keySet()).stream()
            .filter(t -> (isMe(t.getPerson()) || ProjectService.seesTeam(visible.get(t.getProjectId()))) && (who == null || t.getPerson().equalsIgnoreCase(who)))
            .map(t -> dto(t, visible.get(t.getProjectId()))).toList();
    }

    public TimeEntryDto submit(UUID id) {
        return withEntry(id, (p, t) -> {
            check(isMe(t.getPerson()) || ProjectService.manages(p), "Only the person or the project manager submits time.");
            t.submit();
        });
    }

    public TimeEntryDto approve(UUID id) {
        return withEntry(id, (p, t) -> {
            check(ProjectService.manages(p), "Only the project manager or an approver approves time.");
            t.approve(CurrentUser.userName());
        });
    }

    public TimeEntryDto reject(UUID id, RejectTimeRequest r) {
        return withEntry(id, (p, t) -> {
            check(ProjectService.manages(p), "Only the project manager or an approver rejects time.");
            t.reject(CurrentUser.userName(), r.reason());
        });
    }

    private static void check(boolean allowed, String message) {
        if (!allowed) {
            throw PrjErrors.notAllowed(message).toException();
        }
    }

    /** A draft or rejected entry of the user's own (or any, for the manager). */
    public void delete(UUID id) {
        var entry = entry(id);
        if (!entry.canEdit() || !isMe(entry.getPerson()) && !ProjectService.manages(projectOf(entry))) {
            throw PrjErrors.rule("time_state", "Only your own draft or rejected time is deleted.").toException();
        }
        store.remove(entry);
        store.flush();
    }

    private TimeEntryDto withEntry(UUID id, BiConsumer<Project, TimeEntry> work) {
        var entry = entry(id);
        var project = projectOf(entry);
        work.accept(project, entry);
        store.flush();
        return dto(entry, project);
    }

    private TimeEntry entry(UUID id) {
        var entry = store.lock(TimeEntry.class, id);
        return ProjectService.found(entry == null || !CurrentUser.get().seesUnit(projectOf(entry).getBranch()) ? null : entry, PrjErrors.notFound("Time entry", id.toString()));
    }

    private Project projectOf(TimeEntry entry) { return store.find(Project.class, entry.getProjectId()); }

    private static TimeEntryDto dto(TimeEntry t, Project p) {
        var task = ProjectService.task(p, t.getTaskId());
        var rates = ProjectService.seesTeam(p);
        return new TimeEntryDto(t.getId(), p.getCode(), p.getName(), task == null ? "" : task.getCode(), task == null ? "" : task.getName(), t.getPerson(), t.getWorkDate(), t.getHours(),
            t.getDescription(), t.isBillable(), rates ? t.cost() : null, rates ? t.value() : null, t.getStatus(), t.getApprovedBy(), t.getRejectReason(), t.getInvoiceNumber(),
            t.getStatus() == TimeStatus.Submitted && ProjectService.manages(p) && !isMe(t.getPerson()));
    }
}
