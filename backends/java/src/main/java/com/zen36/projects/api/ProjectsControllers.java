package com.zen36.projects.api;

import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.projects.application.*;
import com.zen36.projects.application.ProjectDtos.*;
import com.zen36.projects.domain.*;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The project routes of the contract. */
public final class ProjectsControllers {

    private ProjectsControllers() { }

    @RestController
    @RequestMapping("/api/v1/prj/projects")
    public static class Projects {

        private final ProjectService projects;
        private final ProjectBillingService billing;

        public Projects(ProjectService projects, ProjectBillingService billing) {
            this.projects = projects;
            this.billing = billing;
        }

        @GetMapping
        @RequirePermission("prj.projects.view")
        public List<ProjectSummaryDto> list(@RequestParam(required = false) ProjectStatus status, @RequestParam(required = false) String manager) {
            return projects.list(status, manager);
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("prj.projects.manage")
        public ProjectDto create(@Valid @RequestBody CreateProjectRequest request) { return projects.create(request); }

        @GetMapping("/{code}")
        @RequirePermission("prj.projects.view")
        public ProjectDto get(@PathVariable String code) { return projects.get(code); }

        @PutMapping("/{code}")
        @RequirePermission("prj.projects.manage")
        public ProjectDto update(@PathVariable String code, @Valid @RequestBody UpdateProjectRequest request) { return projects.update(code, request); }

        /** Active, OnHold, Completed (no time waiting for approval) or Closed (from Completed, nothing left to bill; final). */
        @PostMapping("/{code}/status")
        @RequirePermission("prj.projects.manage")
        public ProjectDto status(@PathVariable String code, @RequestParam ProjectStatus status) { return projects.setStatus(code, status); }

        @PostMapping("/{code}/tasks")
        @RequirePermission("prj.projects.manage")
        public ProjectDto addTask(@PathVariable String code, @Valid @RequestBody TaskRequest request) { return projects.addTask(code, request); }

        @PutMapping("/{code}/tasks/{task}")
        @RequirePermission("prj.projects.manage")
        public ProjectDto updateTask(@PathVariable String code, @PathVariable String task, @Valid @RequestBody UpdateTaskRequest request) {
            return projects.updateTask(code, task, request);
        }

        /** Adds a person to the team or changes their hourly cost and bill rates. */
        @PutMapping("/{code}/members")
        @RequirePermission("prj.projects.manage")
        public ProjectDto member(@PathVariable String code, @Valid @RequestBody MemberRequest request) { return projects.setMember(code, request); }

        @PostMapping("/{code}/milestones")
        @RequirePermission("prj.projects.manage")
        public ProjectDto addMilestone(@PathVariable String code, @Valid @RequestBody MilestoneRequest request) { return projects.addMilestone(code, request); }

        /** Corrects a milestone that is not reached yet. */
        @PutMapping("/{code}/milestones/{id}")
        @RequirePermission("prj.projects.manage")
        public ProjectDto updateMilestone(@PathVariable String code, @PathVariable UUID id, @Valid @RequestBody MilestoneRequest request) {
            return projects.updateMilestone(code, id, request);
        }

        @PostMapping("/{code}/milestones/{id}/reach")
        @RequirePermission("prj.projects.manage")
        public ProjectDto reach(@PathVariable String code, @PathVariable UUID id) { return projects.reachMilestone(code, id); }

        @PostMapping("/{code}/milestones/{id}/invoice")
        @RequirePermission("prj.billing")
        public ProjectInvoiceDto invoiceMilestone(@PathVariable String code, @PathVariable UUID id) { return billing.invoiceMilestone(code, id); }

        @GetMapping("/{code}/costs")
        @RequirePermission("prj.projects.view")
        public List<ProjectCostDto> costs(@PathVariable String code) { return projects.costs(code); }

        @PostMapping("/{code}/costs")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("prj.costs.manage")
        public ProjectCostDto addCost(@PathVariable String code, @Valid @RequestBody CostRequest request) { return projects.addCost(code, request); }

        @DeleteMapping("/{code}/costs/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("prj.costs.manage")
        public void deleteCost(@PathVariable String code, @PathVariable UUID id) { projects.deleteCost(code, id); }

        @GetMapping("/{code}/invoices")
        @RequirePermission("prj.projects.view")
        public List<ProjectInvoiceDto> invoices(@PathVariable String code) { return billing.invoices(code); }

        /** After finance rejected the invoice: what it billed can be billed again. */
        @PostMapping("/{code}/invoices/{sequence}/free")
        @RequirePermission("prj.billing")
        public ProjectInvoiceDto freeInvoice(@PathVariable String code, @PathVariable int sequence) { return billing.free(code, sequence); }

        /** Invoices approved billable time and billable costs up to a date through AR. Safe to retry. */
        @PostMapping("/{code}/bill")
        @RequirePermission("prj.billing")
        public ProjectInvoiceDto bill(@PathVariable String code, @Valid @RequestBody BillProjectRequest request) { return billing.bill(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/prj/choices")
    public static class ProjectChoices {

        private final ProjectChoicesService choices;

        public ProjectChoices(ProjectChoicesService choices) { this.choices = choices; }

        @GetMapping
        @RequirePermission("prj.projects.manage")
        public ProjectChoicesDto get() { return choices.get(); }
    }

    @RestController
    @RequestMapping("/api/v1/prj/billing")
    public static class ProjectBilling {

        private final ProjectBillingService billing;

        public ProjectBilling(ProjectBillingService billing) { this.billing = billing; }

        @GetMapping
        @RequirePermission("prj.billing")
        public List<BillingSummaryDto> list() { return billing.billingList(); }

        /** What billing up to a date (default today) would invoice, and the invoices so far. */
        @GetMapping("/{code}")
        @RequirePermission("prj.billing")
        public ProjectBillingDto get(@PathVariable String code, @RequestParam(required = false) LocalDate upTo) { return billing.billing(code, upTo); }
    }

    @RestController
    @RequestMapping("/api/v1/prj/time")
    public static class Time {

        private final ProjectTimeService time;

        public Time(ProjectTimeService time) { this.time = time; }

        /** The projects the signed-in user may log time on now, with their open tasks. */
        @GetMapping("/projects")
        @RequirePermission("prj.time.log")
        public List<TimeProjectDto> projects() { return time.timeProjects(); }

        /** One's own time, and everyone's on projects one manages, approves or may open. */
        @GetMapping
        @RequirePermission({"prj.time.log", "prj.time.approve"})
        public List<TimeEntryDto> list(@RequestParam(required = false) String project, @RequestParam(required = false) String person,
            @RequestParam(required = false) TimeStatus status, @RequestParam LocalDate from, @RequestParam LocalDate to) {
            return time.time(project, person, status, from, to);
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("prj.time.log")
        public TimeEntryDto log(@Valid @RequestBody LogTimeRequest request) { return time.log(request); }

        @PostMapping("/{id}/submit")
        @RequirePermission("prj.time.log")
        public TimeEntryDto submit(@PathVariable UUID id) { return time.submit(id); }

        @PostMapping("/{id}/approve")
        @RequirePermission({"prj.time.log", "prj.time.approve"})
        public TimeEntryDto approve(@PathVariable UUID id) { return time.approve(id); }

        @PostMapping("/{id}/reject")
        @RequirePermission({"prj.time.log", "prj.time.approve"})
        public TimeEntryDto reject(@PathVariable UUID id, @Valid @RequestBody RejectTimeRequest request) { return time.reject(id, request); }

        @DeleteMapping("/{id}")
        @ResponseStatus(HttpStatus.NO_CONTENT)
        @RequirePermission("prj.time.log")
        public void delete(@PathVariable UUID id) { time.delete(id); }
    }
}
