package com.zen36.projects.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxCalculator;
import com.zen36.projects.application.ProjectDtos.*;
import com.zen36.projects.contracts.ProjectCosting;
import com.zen36.projects.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Arrays;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Projects with their tasks, team and milestones, and the costs booked to them. */
@Service
@Transactional
public class ProjectService implements ProjectCosting {

    private static final String APPROVE = "prj.time.approve";
    private static final String VIEW = "prj.projects.view";

    private final Store store;
    private final DocumentNumbers numbers;
    private final Receivables receivables;
    private final ChartOfAccounts chart;
    private final TaxCalculator tax;

    ProjectService(Store store, DocumentNumbers numbers, Receivables receivables, ChartOfAccounts chart, TaxCalculator tax) {
        this.store = store;
        this.numbers = numbers;
        this.receivables = receivables;
        this.chart = chart;
        this.tax = tax;
    }

    static LocalDate today() { return BusinessTime.today(); }

    static <T> T found(T record, Error missing) {
        if (record == null) {
            throw missing.toException();
        }
        return record;
    }

    static boolean manages(Project p) { return CurrentUser.get().has(APPROVE) || p.getManager().equalsIgnoreCase(CurrentUser.userName()); }

    /** Someone else's time, and what an hour costs and brings, is for whoever runs the project or may open it. */
    static boolean seesTeam(Project p) { return manages(p) || CurrentUser.get().has(VIEW); }

    /** Refused as not found when its branch is not the user's. */
    Project project(String code) {
        var project = store.byCode(Project.class, code(code));
        return found(project != null && CurrentUser.get().seesUnit(project.getBranch()) ? project : null, PrjErrors.notFound("Project", code(code)));
    }

    /** For a change: two at once wait for each other. */
    Project locked(String code) { return store.lock(Project.class, project(code).getId()); }

    /** What a list may show: the user's branches only. */
    List<Project> visible(Collection<ProjectStatus> statuses) {
        var caller = CurrentUser.get();
        return store.list(Project.class, "select p from Project p where p.status in ?1 order by p.code", statuses).stream().filter(p -> caller.seesUnit(p.getBranch())).toList();
    }

    // ---- Projects

    public ProjectDto create(CreateProjectRequest r) {
        var project = Project.create(r.code(), r.details());
        checkBilling(project);
        store.add(project);
        store.flushOr(PrjErrors.exists("Project", project.getCode()));
        return dto(project);
    }

    public ProjectDto update(String code, UpdateProjectRequest r) {
        return withOpen(code, p -> {
            if ((r.billing() != p.getBilling() || !code(r.customerCode()).equals(code(p.getCustomerCode()))) && !invoices(p).isEmpty()) {
                throw PrjErrors.rule("invoiced", "Project " + p.getCode() + " has invoices: its billing method and customer stay.").toException();
            }
            p.change(r.details());
            checkBilling(p);
        });
    }

    /** What invoices will use must exist now, not fail on the day of billing. */
    private void checkBilling(Project p) {
        if (p.getCustomerCode() == null) {
            return;
        }
        var customer = receivables.customer(p.getCustomerCode());
        if (customer == null || !customer.isActive()) {
            throw PrjErrors.notFound("Customer", p.getCustomerCode()).toException();
        }
        if (chart.accounts(List.of(p.getIncomeAccountCode())).stream().noneMatch(a -> a.isActive() && a.type().equals("Income"))) {
            throw PrjErrors.rule("income_account", "Account " + p.getIncomeAccountCode() + " is not an active income account.").toException();
        }
        if (p.getTaxCode() != null && tax.usable().stream().noneMatch(t -> t.code().equals(p.getTaxCode()))) {
            throw PrjErrors.rule("tax_code", "Tax code " + p.getTaxCode() + " is not one in use.").toException();
        }
    }

    public ProjectDto setStatus(String code, ProjectStatus status) {
        var p = locked(code);
        if (status == ProjectStatus.Completed || status == ProjectStatus.Closed) {
            var open = store.list(TimeEntry.class, "select t from TimeEntry t where t.projectId = ?1 and t.status in ?2", p.getId(), List.of(TimeStatus.Draft, TimeStatus.Submitted)).size();
            if (open > 0) {
                throw PrjErrors.rule("pending_time", open + " time entries are not approved or rejected yet.").toException();
            }
        }
        if (status == ProjectStatus.Closed && unbilled(p, null).total().add(p.reachedAmount()).signum() > 0) {
            throw PrjErrors.rule("unbilled", "Project " + p.getCode() + " has unbilled time, costs or milestones: bill them first.").toException();
        }
        if (status == ProjectStatus.Closed) {
            for (var i : invoices(p)) {
                var ar = i.getRejectedOn() == null ? receivables.findInvoice(p.getCustomerCode(), i.getReference()) : null;
                if (ar != null && !ar.posted()) {
                    throw PrjErrors.rule("invoice_not_posted", "Invoice " + i.getInvoiceNumber() + " is not approved: a closed project could not be billed again if it is rejected.")
                        .toException();
                }
            }
        }
        p.moveTo(status);
        store.flush();
        return dto(p);
    }

    @Transactional(readOnly = true)
    public List<ProjectSummaryDto> list(ProjectStatus status, String manager) {
        var names = customerNames();
        var who = clean(manager);
        return visible(status == null ? List.of(ProjectStatus.values()) : List.of(status)).stream().filter(p -> who == null || p.getManager().equalsIgnoreCase(who))
            .map(p -> new ProjectSummaryDto(p.getCode(), p.getName(), p.getManager(), p.getCustomerCode(), nameOf(names, p), p.getBilling(), p.getStatus())).toList();
    }

    Map<String, String> customerNames() { return receivables.customers().stream().collect(Collectors.toMap(c -> c.code(), c -> c.name())); }

    static String nameOf(Map<String, String> names, Project p) { return p.getCustomerCode() == null ? null : names.getOrDefault(p.getCustomerCode(), p.getCustomerCode()); }

    @Transactional(readOnly = true)
    public ProjectDto get(String code) { return dto(project(code)); }

    public ProjectDto addTask(String code, TaskRequest r) { return withOpen(code, p -> p.addTask(r.code(), r.name(), orZero(r.budgetHours()), orZero(r.budgetCost()))); }

    public ProjectDto updateTask(String code, String task, UpdateTaskRequest r) {
        return withOpen(code, p -> found(p.task(task), PrjErrors.notFound("Task", code(task))).change(r.name(), r.budgetHours(), r.budgetCost(), r.closed()));
    }

    public ProjectDto setMember(String code, MemberRequest r) { return withOpen(code, p -> p.setMember(r.userName(), r.role(), r.costRate(), r.billRate())); }

    public ProjectDto addMilestone(String code, MilestoneRequest r) { return withOpen(code, p -> p.addMilestone(r.name(), r.dueDate(), r.amount())); }

    public ProjectDto updateMilestone(String code, UUID id, MilestoneRequest r) { return withOpen(code, p -> p.changeMilestone(milestone(p, id), r.name(), r.dueDate(), r.amount())); }

    public ProjectDto reachMilestone(String code, UUID id) { return withOpen(code, p -> milestone(p, id).reach(today())); }

    static Milestone milestone(Project p, UUID id) { return found(p.milestone(id), PrjErrors.notFound("Milestone", id.toString())); }

    private ProjectDto withOpen(String code, Consumer<Project> work) {
        var project = locked(code);
        if (project.getStatus() == ProjectStatus.Closed) {
            throw PrjErrors.notActive(project.getCode()).toException();
        }
        work.accept(project);
        store.flush();
        return dto(project);
    }

    // ---- Costs

    @Transactional(readOnly = true)
    public List<ProjectCostDto> costs(String code) {
        var p = project(code);
        return costs(p).stream().map(c -> dto(c, p)).toList();
    }

    private List<ProjectCost> costs(Project p) { return store.list(ProjectCost.class, "select c from ProjectCost c where c.projectId = ?1 order by c.costDate, c.createdAt", p.getId()); }

    public ProjectCostDto addCost(String code, CostRequest r) {
        var p = project(code);
        var cost = ProjectCost.create(p, workTask(p, r.taskCode()), r.date(), r.type(), r.description(), r.amount(), !Boolean.FALSE.equals(r.billable()), orZero(r.markupPercent()),
            new ProjectCost.Origin(CostSource.Manual, null));
        store.add(cost);
        store.flush();
        return dto(cost, p);
    }

    /** The open task of an active project. */
    static ProjectTask workTask(Project p, String taskCode) {
        if (p.getStatus() != ProjectStatus.Active) {
            throw PrjErrors.notActive(p.getCode()).toException();
        }
        var task = found(p.task(taskCode), PrjErrors.notFound("Task", code(taskCode)));
        if (task.isClosed()) {
            throw PrjErrors.rule("task_closed", "Task " + task.getCode() + " is closed.").toException();
        }
        return task;
    }

    /** A manual cost not yet invoiced is removed; costs sent by other modules are reversed by them with a negative cost. */
    public void deleteCost(String code, UUID id) {
        var p = locked(code);
        var cost = store.find(ProjectCost.class, id);
        found(cost == null || !cost.getProjectId().equals(p.getId()) ? null : cost, PrjErrors.notFound("Cost", id.toString()));
        if (cost.getSource() != CostSource.Manual || cost.getInvoiceNumber() != null || p.getStatus() == ProjectStatus.Closed) {
            throw PrjErrors.rule("cost_locked", "Only a manual cost not yet invoiced, on a project not closed, is deleted.").toException();
        }
        store.remove(cost);
        store.flush();
    }

    @Override
    public void recordCost(Cost c) {
        var type = named(CostType.values(), c.type());
        var source = named(CostSource.values(), c.source());
        var key = clean(c.sourceKey());
        if (type == null || source == null || source == CostSource.Manual || key == null) {
            throw PrjErrors.invalid("Type, a non-manual source and a source key are required.").toException();
        }
        numbers.lock("prj.cost:" + key); // the same line sent twice at once is still recorded once
        if (store.first(ProjectCost.class, "select x from ProjectCost x where x.sourceKey = ?1", key) != null) {
            return;
        }
        var p = found(store.byCode(Project.class, code(c.projectCode())), PrjErrors.notFound("Project", code(c.projectCode())));
        store.add(ProjectCost.create(p, workTask(p, c.taskCode()), c.date(), type, c.description(), c.amount(), c.billable(), BigDecimal.ZERO, new ProjectCost.Origin(source, key)));
        store.flush();
    }

    /** Null when no value has the name. */
    private static <E extends Enum<E>> E named(E[] values, String name) { return Arrays.stream(values).filter(v -> v.name().equalsIgnoreCase(clean(name))).findFirst().orElse(null); }

    // ---- What billing and the answers share

    /** Approved billable time and billable costs not invoiced yet. */
    record Unbilled(List<TimeEntry> time, List<ProjectCost> costs) {
        BigDecimal total() { return sum(time.stream().map(TimeEntry::value)).add(sum(costs.stream().map(ProjectCost::getBillAmount))); }
    }

    static BigDecimal sum(Stream<BigDecimal> amounts) { return amounts.reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** Dated up to upTo; all when null. */
    Unbilled unbilled(Project p, LocalDate upTo) {
        var last = upTo == null ? LocalDate.of(9999, 12, 31) : upTo;
        return new Unbilled(store.list(TimeEntry.class, "select t from TimeEntry t where t.projectId = ?1 and t.billable = true and t.status = ?2 and t.invoiceNumber is null and t.workDate <= ?3"
            + " order by t.workDate, t.createdAt", p.getId(), TimeStatus.Approved, last),
            store.list(ProjectCost.class, "select c from ProjectCost c where c.projectId = ?1 and c.billable = true and c.invoiceNumber is null and c.costDate <= ?2 order by c.costDate, c.createdAt",
                p.getId(), last));
    }

    List<ProjectInvoice> invoices(Project p) { return store.list(ProjectInvoice.class, "select i from ProjectInvoice i where i.projectId = ?1 order by i.sequence", p.getId()); }

    /** Without the invoices whose hours, costs or milestone were freed after a rejection. */
    BigDecimal billed(Project p) { return sum(invoices(p).stream().filter(i -> i.getRejectedOn() == null).map(ProjectInvoice::getAmount)); }

    ProjectDto dto(Project p) {
        var time = store.list(TimeEntry.class, "select t from TimeEntry t where t.projectId = ?1 and t.status = ?2", p.getId(), TimeStatus.Approved);
        var costs = costs(p);
        var unbilled = sum(time.stream().filter(t -> t.getInvoiceNumber() == null).map(TimeEntry::value))
            .add(sum(costs.stream().filter(c -> c.isBillable() && c.getInvoiceNumber() == null).map(ProjectCost::getBillAmount)))
            .add(p.getBilling() == BillingMethod.FixedPrice ? p.reachedAmount() : BigDecimal.ZERO);
        var tasks = p.getTasks().stream().sorted(Comparator.comparing(ProjectTask::getCode)).map(t -> new ProjectTaskDto(t.getCode(), t.getName(), t.getBudgetHours(), t.getBudgetCost(), t.isClosed(),
            sum(time.stream().filter(x -> x.getTaskId().equals(t.getId())).map(TimeEntry::getHours)), sum(Stream.concat(time.stream().filter(x -> x.getTaskId().equals(t.getId())).map(TimeEntry::cost),
                costs.stream().filter(c -> c.getTaskId().equals(t.getId())).map(ProjectCost::getAmount))))).toList();
        return new ProjectDto(p.getCode(), p.getName(), p.getManager(), p.getCustomerCode(), nameOf(customerNames(), p), p.getBranch(), p.getBilling(), p.getContractValue(), p.getIncomeAccountCode(),
            p.getTaxCode(), p.getStartDate(), p.getEndDate(), p.getStatus(), sum(tasks.stream().map(ProjectTaskDto::budgetHours)), sum(tasks.stream().map(ProjectTaskDto::budgetCost)),
            sum(tasks.stream().map(ProjectTaskDto::hours)), sum(tasks.stream().map(ProjectTaskDto::cost)), billed(p), unbilled, tasks,
            p.getMembers().stream().sorted(Comparator.comparing(ProjectMember::getUserName)).map(ProjectMemberDto::of).toList(), milestones(p));
    }

    static List<MilestoneDto> milestones(Project p) { return p.getMilestones().stream().sorted(Comparator.comparing(Milestone::getSequence)).map(MilestoneDto::of).toList(); }

    /** Null when it is not one of the project's. */
    static ProjectTask task(Project p, UUID id) { return p.getTasks().stream().filter(t -> t.getId().equals(id)).findFirst().orElse(null); }

    private static ProjectCostDto dto(ProjectCost c, Project p) {
        var task = task(p, c.getTaskId());
        return new ProjectCostDto(c.getId(), task == null ? "" : task.getCode(), c.getCostDate(), c.getType(), c.getDescription(), c.getAmount(), c.isBillable(), c.getBillAmount(), c.getSource(),
            c.getSourceKey(), c.getInvoiceNumber());
    }
}
