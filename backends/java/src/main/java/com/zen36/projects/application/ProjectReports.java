package com.zen36.projects.application;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.money;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.number;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.of;
import static com.zen36.projects.application.ProjectService.sum;

import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import com.zen36.projects.application.ProjectDtos.ProjectDto;
import com.zen36.projects.domain.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.EnumSet;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Project profitability, budget vs actual per task, timesheets and work in progress, of the projects the user may see. */
@Component
@Transactional(readOnly = true)
class ProjectReports implements ReportSource {

    private static final String PERMISSION = "prj.reports.view";
    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("prj.summary", "Project profitability", "prj", PERMISSION, "Per project: budget, approved hours and cost, billed, unbilled and margin.",
            List.of(of("status", "Status (Active, OnHold, Completed, Closed)", ParameterType.Text)),
            List.of(text("project", "Project"), text("name", "Name"), text("customer", "Customer"), text("billing", "Billing"), text("status", "Status"), money("budgetCost", "Budget cost"),
                number("hours", "Hours"), money("cost", "Cost"), money("billed", "Billed"), money("unbilled", "Unbilled"), money("margin", "Margin"), number("budgetUsed", "Budget used %"))),
        new ReportDefinition("prj.tasks", "Budget vs actual by task", "prj", PERMISSION, "Budgeted and approved hours and cost per task of a project.",
            List.of(needed("project", "Project", ParameterType.Text)),
            List.of(text("task", "Task"), text("name", "Name"), number("budgetHours", "Budget hours"), number("hours", "Hours"), money("budgetCost", "Budget cost"), money("cost", "Cost"),
                money("variance", "Cost left"))),
        new ReportDefinition("prj.timesheets", "Timesheets", "prj", PERMISSION, "Approved hours between two days per person and project.",
            List.of(needed("from", "From", ParameterType.Date), needed("to", "To", ParameterType.Date)),
            List.of(text("person", "Person"), text("project", "Project"), number("hours", "Hours"), number("billableHours", "Billable hours"), money("cost", "Cost"), money("value", "Billable value"),
                number("utilisation", "Billable %"))),
        new ReportDefinition("prj.wip", "Work in progress", "prj", PERMISSION, "Approved billable time, billable costs and reached milestones not invoiced yet.", List.of(),
            List.of(text("project", "Project"), text("customer", "Customer"), money("time", "Time"), money("costs", "Costs"), money("milestones", "Milestones"), money("total", "Total"))));

    private final Store store;
    private final ProjectService projects;

    ProjectReports(Store store, ProjectService projects) {
        this.store = store;
        this.projects = projects;
    }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        return switch (code) {
            case "prj.summary" -> summary(args.text("status"));
            case "prj.tasks" -> tasks(projects.get(args.text("project")));
            case "prj.timesheets" -> timesheets(args.date("from"), args.date("to"));
            default -> workInProgress();
        };
    }

    private List<Project> all() { return projects.visible(EnumSet.allOf(ProjectStatus.class)); }

    private ReportDataset summary(String wanted) {
        var statuses = Arrays.stream(ProjectStatus.values()).filter(s -> wanted == null || s.name().equalsIgnoreCase(wanted)).toList();
        if (statuses.isEmpty()) {
            throw PrjErrors.invalid("Status is Active, OnHold, Completed or Closed.").toException();
        }
        var found = ReportDataset.of(projects.visible(statuses).stream().map(projects::dto).map(d -> row(d.code(), d.name(), d.customerCode(), d.billing().name(), d.status().name(), d.budgetCost(),
            d.hours(), d.cost(), d.billed(), d.unbilled(), d.billed().add(d.unbilled()).subtract(d.cost()), percent(d.cost(), d.budgetCost()))));
        return found.withTotals(null, null, null, null, null, found.sum(5), found.sum(6), found.sum(7), found.sum(8), found.sum(9), found.sum(10), null);
    }

    /** Null of nothing. */
    private static BigDecimal percent(BigDecimal part, BigDecimal whole) { return whole.signum() == 0 ? null : HUNDRED.multiply(part).divide(whole, 1, RoundingMode.HALF_UP); }

    private static ReportDataset tasks(ProjectDto p) {
        return ReportDataset.of(p.tasks().stream().map(t -> row(t.code(), t.name(), t.budgetHours(), t.hours(), t.budgetCost(), t.cost(), t.budgetCost().subtract(t.cost()))))
            .withTotals(null, null, p.budgetHours(), p.hours(), p.budgetCost(), p.cost(), p.budgetCost().subtract(p.cost()));
    }

    private ReportDataset timesheets(LocalDate from, LocalDate to) {
        var codes = all().stream().collect(Collectors.toMap(Project::getId, Project::getCode));
        var perPerson = new TreeMap<String, Map<String, List<TimeEntry>>>();
        store.list(TimeEntry.class, "select t from TimeEntry t where t.status = ?1 and t.workDate between ?2 and ?3", TimeStatus.Approved, from, to).stream().filter(t -> codes.containsKey(t.getProjectId()))
            .forEach(t -> perPerson.computeIfAbsent(t.getPerson(), p -> new TreeMap<>()).computeIfAbsent(codes.get(t.getProjectId()), p -> new ArrayList<>()).add(t));
        var found = ReportDataset.of(perPerson.entrySet().stream().flatMap(p -> p.getValue().entrySet().stream().map(e -> {
            var hours = sum(e.getValue().stream().map(TimeEntry::getHours));
            var billable = sum(e.getValue().stream().filter(TimeEntry::isBillable).map(TimeEntry::getHours));
            return row(p.getKey(), e.getKey(), hours, billable, sum(e.getValue().stream().map(TimeEntry::cost)), sum(e.getValue().stream().map(TimeEntry::value)), percent(billable, hours));
        })));
        return found.withTotals(null, null, found.sum(2), found.sum(3), found.sum(4), found.sum(5), null);
    }

    private ReportDataset workInProgress() {
        var found = ReportDataset.of(all().stream().filter(p -> p.getBilling() != BillingMethod.NonBillable).map(p -> {
            var open = projects.unbilled(p, null);
            var time = sum(open.time().stream().map(TimeEntry::value));
            var costs = sum(open.costs().stream().map(ProjectCost::getBillAmount));
            return row(p.getCode(), p.getCustomerCode(), time, costs, p.reachedAmount(), time.add(costs).add(p.reachedAmount()));
        }).filter(r -> ((BigDecimal) r.getLast()).signum() != 0));
        return found.withTotals(null, null, found.sum(2), found.sum(3), found.sum(4), found.sum(5));
    }
}
