package com.zen36.projects.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.UUID;

/** A project (job) with its tasks (work breakdown), team with cost and bill rates, and milestones. */
@Entity
@Table(name = "projects", schema = "prj")
public class Project extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "manager", nullable = false, length = 100)
    private String manager;

    @Column(name = "customer_code", length = 30)
    private String customerCode;

    @Column(name = "branch", length = 50)
    private String branch;

    @Convert(converter = BillingMethod.Column.class)
    @Column(name = "billing", nullable = false)
    private BillingMethod billing;

    @Column(name = "contract_value", nullable = false, precision = 19, scale = 2)
    private BigDecimal contractValue = BigDecimal.ZERO;

    @Column(name = "income_account_code", length = 20)
    private String incomeAccountCode;

    @Column(name = "tax_code", length = 10)
    private String taxCode;

    @Column(name = "start_date", nullable = false)
    private LocalDate startDate;

    @Column(name = "end_date")
    private LocalDate endDate;

    @Convert(converter = ProjectStatus.Column.class)
    @Column(name = "status", nullable = false)
    private ProjectStatus status = ProjectStatus.Active;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private List<ProjectTask> tasks = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private List<ProjectMember> members = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private List<Milestone> milestones = new ArrayList<>();

    protected Project() { }

    /** What a user enters. Customer, income account and tax code are only for a billable project, the contract value only for a fixed price. */
    public record Details(String name, String manager, BillingMethod billing, LocalDate startDate, LocalDate endDate, String customerCode, BigDecimal contractValue, String incomeAccountCode,
                          String taxCode, String branch) { }

    public static Project create(String code, Details details) {
        var project = new Project();
        project.code = PrjErrors.codeOf(code, "Project code");
        project.change(details);
        return project;
    }

    public void change(Details d) {
        if (unfit(d.name(), 200) || unfit(d.manager(), 100)) {
            throw PrjErrors.invalid("Name (up to 200) and manager (a user name) are required.").toException();
        }
        if (d.endDate() != null && d.endDate().isBefore(d.startDate()) || PrjErrors.unfitMoney(d.contractValue())) {
            throw PrjErrors.invalid("Check the billing method, the dates (end on or after start) and the contract value.").toException();
        }
        var billable = d.billing() != BillingMethod.NonBillable;
        if (billable && (clean(d.customerCode()) == null || clean(d.incomeAccountCode()) == null)) {
            throw PrjErrors.invalid("A billable project needs a customer and an income account.").toException();
        }
        var fixed = d.billing() == BillingMethod.FixedPrice;
        if (fixed && (d.contractValue().signum() <= 0 || d.contractValue().compareTo(milestonesBut(null)) < 0)) {
            throw PrjErrors.invalid("A fixed-price project needs a contract value of at least its milestones.").toException();
        }
        name = d.name().trim();
        manager = d.manager().trim();
        billing = d.billing();
        startDate = d.startDate();
        endDate = d.endDate();
        customerCode = billable ? code(d.customerCode()) : null;
        incomeAccountCode = billable ? clean(d.incomeAccountCode()) : null;
        taxCode = billable && clean(d.taxCode()) != null ? code(d.taxCode()) : null;
        contractValue = fixed ? d.contractValue() : BigDecimal.ZERO;
        branch = clean(d.branch());
    }

    /** Active or on hold, then completed, then closed (closed is final; completed can be reopened). */
    public void moveTo(ProjectStatus to) {
        if (status == ProjectStatus.Closed || to == status || to == ProjectStatus.Closed && status != ProjectStatus.Completed) {
            throw PrjErrors.rule("status", "Project " + code + " cannot go from " + status + " to " + to + ".").toException();
        }
        status = to;
    }

    public void addTask(String taskCode, String taskName, BigDecimal budgetHours, BigDecimal budgetCost) {
        var fitting = PrjErrors.codeOf(taskCode, "Task code");
        var task = new ProjectTask(this, fitting);
        task.change(taskName, budgetHours, budgetCost, false);
        if (task(fitting) != null) {
            throw PrjErrors.exists("Task", fitting).toException();
        }
        tasks.add(task);
    }

    /** Null when there is none. */
    public ProjectTask task(String taskCode) { return tasks.stream().filter(t -> t.getCode().equals(code(taskCode))).findFirst().orElse(null); }

    /** Adds the person to the team or changes their role and rates (new time uses the new rates). */
    public void setMember(String userName, String role, BigDecimal costRate, BigDecimal billRate) {
        if (unfit(userName, 100) || PrjErrors.unfitMoney(costRate) || PrjErrors.unfitMoney(billRate)) {
            throw PrjErrors.invalid("User name and hourly cost and bill rates of zero or more are required.").toException();
        }
        var member = member(userName);
        if (member == null) {
            member = new ProjectMember(this, userName.trim());
            members.add(member);
        }
        member.change(clean(role), costRate, billRate);
    }

    /** Null when they are not on the team. */
    public ProjectMember member(String userName) { return members.stream().filter(m -> m.getUserName().equalsIgnoreCase(clean(userName))).findFirst().orElse(null); }

    /** Null when there is none. */
    public Milestone milestone(UUID id) { return milestones.stream().filter(m -> m.getId().equals(id)).findFirst().orElse(null); }

    public void addMilestone(String milestoneName, LocalDate dueDate, BigDecimal amount) {
        if (billing != BillingMethod.FixedPrice) {
            throw PrjErrors.rule("not_fixed_price", "Milestones are for fixed-price projects.").toException();
        }
        checkMilestone(null, milestoneName, amount);
        var milestone = new Milestone(this, milestones.size() + 1);
        milestone.change(milestoneName.trim(), dueDate, amount);
        milestones.add(milestone);
    }

    /** Corrects a milestone that is not reached yet. */
    public void changeMilestone(Milestone milestone, String milestoneName, LocalDate dueDate, BigDecimal amount) {
        if (milestone.getStatus() != MilestoneStatus.Pending) {
            throw PrjErrors.rule("milestone_state", "Milestone " + milestone.getSequence() + " is " + milestone.getStatus() + ": only one not reached yet is changed.").toException();
        }
        checkMilestone(milestone, milestoneName, amount);
        milestone.change(milestoneName.trim(), dueDate, amount);
    }

    private void checkMilestone(Milestone changed, String milestoneName, BigDecimal amount) {
        if (unfit(milestoneName, 200) || amount.signum() == 0 || PrjErrors.unfitMoney(amount)) {
            throw PrjErrors.invalid("Milestone name and an amount above zero are required.").toException();
        }
        if (milestonesBut(changed).add(amount).compareTo(contractValue) > 0) {
            throw PrjErrors.rule("over_contract", String.format(Locale.ROOT, "Milestones would exceed the contract value %,.2f.", contractValue)).toException();
        }
    }

    private BigDecimal milestonesBut(Milestone one) { return milestones.stream().filter(m -> m != one).map(Milestone::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** Reached and not invoiced yet. */
    public BigDecimal reachedAmount() {
        return milestones.stream().filter(m -> m.getStatus() == MilestoneStatus.Reached).map(Milestone::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    public List<ProjectTask> getTasks() { return tasks; }

    public List<ProjectMember> getMembers() { return members; }

    public List<Milestone> getMilestones() { return milestones; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getManager() { return manager; }

    public String getCustomerCode() { return customerCode; }

    public String getBranch() { return branch; }

    public BillingMethod getBilling() { return billing; }

    public BigDecimal getContractValue() { return contractValue; }

    public String getIncomeAccountCode() { return incomeAccountCode; }

    public String getTaxCode() { return taxCode; }

    public LocalDate getStartDate() { return startDate; }

    public LocalDate getEndDate() { return endDate; }

    public ProjectStatus getStatus() { return status; }
}
