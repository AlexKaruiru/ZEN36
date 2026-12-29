package com.zen36.projects.application;

import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.projects.domain.*;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class ProjectDtos {

    private ProjectDtos() { }

    public record CreateProjectRequest(String code, String name, String manager, @NotNull BillingMethod billing, @NotNull LocalDate startDate, LocalDate endDate, String customerCode, BigDecimal contractValue,
                                       String incomeAccountCode, String taxCode, String branch) {
        Project.Details details() {
            return new Project.Details(name, manager, billing, startDate, endDate, customerCode, orZero(contractValue), incomeAccountCode, taxCode, branch);
        }
    }

    public record UpdateProjectRequest(String name, String manager, @NotNull BillingMethod billing, @NotNull LocalDate startDate, LocalDate endDate, String customerCode, BigDecimal contractValue,
                                       String incomeAccountCode, String taxCode, String branch) {
        Project.Details details() {
            return new Project.Details(name, manager, billing, startDate, endDate, customerCode, orZero(contractValue), incomeAccountCode, taxCode, branch);
        }
    }

    public record TaskRequest(String code, String name, BigDecimal budgetHours, BigDecimal budgetCost) { }

    public record UpdateTaskRequest(String name, @NotNull BigDecimal budgetHours, @NotNull BigDecimal budgetCost, boolean closed) { }

    public record MemberRequest(String userName, @NotNull BigDecimal costRate, @NotNull BigDecimal billRate, String role) { }

    public record MilestoneRequest(String name, @NotNull LocalDate dueDate, @NotNull BigDecimal amount) { }

    public record ProjectTaskDto(String code, String name, BigDecimal budgetHours, BigDecimal budgetCost, boolean closed, BigDecimal hours, BigDecimal cost) { }

    public record ProjectMemberDto(String userName, String role, BigDecimal costRate, BigDecimal billRate) {
        static ProjectMemberDto of(ProjectMember m) { return new ProjectMemberDto(m.getUserName(), m.getRole(), m.getCostRate(), m.getBillRate()); }
    }

    public record MilestoneDto(UUID id, int sequence, String name, LocalDate dueDate, BigDecimal amount, MilestoneStatus status, LocalDate reachedOn, String invoiceNumber) {
        static MilestoneDto of(Milestone m) {
            return new MilestoneDto(m.getId(), m.getSequence(), m.getName(), m.getDueDate(), m.getAmount(), m.getStatus(), m.getReachedOn(), m.getInvoiceNumber());
        }
    }

    public record ProjectDto(String code, String name, String manager, String customerCode, String customerName, String branch, BillingMethod billing,
                           BigDecimal contractValue, String incomeAccountCode, String taxCode, LocalDate startDate, LocalDate endDate, ProjectStatus status,
                           BigDecimal budgetHours, BigDecimal budgetCost, BigDecimal hours, BigDecimal cost, BigDecimal billed, BigDecimal unbilled,
                           List<ProjectTaskDto> tasks, List<ProjectMemberDto> members, List<MilestoneDto> milestones) { }

    public record ProjectSummaryDto(String code, String name, String manager, String customerCode, String customerName, BillingMethod billing, ProjectStatus status) { }

    /** person: the signed-in user when null; logging for someone else needs prj.time.approve. billable: yes when left out. */
    public record LogTimeRequest(String projectCode, String taskCode, @NotNull LocalDate date, @NotNull BigDecimal hours, String description, Boolean billable, String person) { }

    /** Cost and Value only for who may see the team's rates; CanDecide: the signed-in user may approve or reject it. */
    public record TimeEntryDto(UUID id, String projectCode, String projectName, String taskCode, String taskName, String person, LocalDate date, BigDecimal hours,
                           String description, boolean billable, BigDecimal cost, BigDecimal value, TimeStatus status, String approvedBy, String rejectReason,
                           String invoiceNumber, boolean canDecide) { }

    /** A project the signed-in user may log time on now. People: who they may log it for. */
    public record TimeProjectDto(String code, String name, LocalDate startDate, boolean billable, List<ProjectChoiceDto> tasks, List<String> people) { }

    /** A code (a user name for people) and its name. */
    public record ProjectChoiceDto(String code, String name) { }

    /** What a project form offers: customers, income accounts, tax codes, people and branches in use, names only. */
    public record ProjectChoicesDto(List<ProjectChoiceDto> customers, List<ProjectChoiceDto> incomeAccounts, List<ProjectChoiceDto> taxCodes, List<ProjectChoiceDto> people,
                           List<ProjectChoiceDto> branches) { }

    public record RejectTimeRequest(String reason) { }

    /** billable: yes when left out. */
    public record CostRequest(String taskCode, @NotNull LocalDate date, @NotNull CostType type, String description, @NotNull BigDecimal amount, Boolean billable, BigDecimal markupPercent) { }

    public record ProjectCostDto(UUID id, String taskCode, LocalDate date, CostType type, String description, BigDecimal amount, boolean billable, BigDecimal billAmount,
                           CostSource source, String sourceKey, String invoiceNumber) { }

    /** Bills approved billable time and billable costs dated up to UpTo (default today). */
    public record BillProjectRequest(LocalDate upTo) { }

    /** Amount is before tax. Posted: approved and in the ledger. CanFree: rejected, and what it billed is not free yet. */
    public record ProjectInvoiceDto(int sequence, String reference, ProjectInvoiceKind kind, String invoiceNumber, BigDecimal amount, LocalDate invoiceDate, LocalDate upTo,
                           UUID invoiceId, boolean posted, boolean rejected, boolean canFree) { }

    /** A billable project that is not closed, with what can be invoiced now. */
    public record BillingSummaryDto(String code, String name, String customerCode, String customerName, BillingMethod billing, ProjectStatus status, BigDecimal billed,
                           BigDecimal unbilled) { }

    /** What the next invoice would say (Lines, up to UpTo, time-and-materials only), the milestones and the invoices so far. Amounts before tax. */
    public record ProjectBillingDto(String code, String name, String customerCode, String customerName, BillingMethod billing, ProjectStatus status, BigDecimal contractValue,
                           String taxCode, LocalDate upTo, List<ProjectBillLineDto> lines, BigDecimal total, List<MilestoneDto> milestones, List<ProjectInvoiceDto> invoices) { }

    public record ProjectBillLineDto(String description, BigDecimal quantity, BigDecimal unitPrice, BigDecimal amount) { }
}
