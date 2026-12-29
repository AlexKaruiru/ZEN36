package com.zen36.projects.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A piece of the work, with its budget. */
@Entity
@Table(name = "tasks", schema = "prj")
public class ProjectTask {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "project_id", nullable = false)
    private Project parent;

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "budget_hours", nullable = false, precision = 9, scale = 2)
    private BigDecimal budgetHours = BigDecimal.ZERO;

    @Column(name = "budget_cost", nullable = false, precision = 19, scale = 2)
    private BigDecimal budgetCost = BigDecimal.ZERO;

    @Column(name = "is_closed", nullable = false)
    private boolean isClosed;

    protected ProjectTask() { }

    ProjectTask(Project parent, String code) {
        this.parent = parent;
        this.code = code;
    }

    public UUID getId() { return id; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public BigDecimal getBudgetHours() { return budgetHours; }

    public BigDecimal getBudgetCost() { return budgetCost; }

    public boolean isClosed() { return isClosed; }

    public void change(String name, BigDecimal budgetHours, BigDecimal budgetCost, boolean closed) {
        if (unfit(name, 200) || budgetHours.signum() < 0 || PrjErrors.unfitMoney(budgetCost)) {
            throw PrjErrors.invalid("Task name (up to 200) and budgets of zero or more are required.").toException();
        }
        this.name = name.trim();
        this.budgetHours = budgetHours;
        this.budgetCost = budgetCost;
        isClosed = closed;
    }
}
