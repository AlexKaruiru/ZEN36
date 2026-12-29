package com.zen36.projects.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.UUID;

/** A cost booked to a project task; billable costs are recharged at amount plus markup on time-and-materials projects. */
@Entity
@Table(name = "costs", schema = "prj")
public class ProjectCost extends AuditableEntity {

    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);
    private static final BigDecimal MOST_MARKUP = BigDecimal.valueOf(1000);

    @Column(name = "project_id", nullable = false)
    private UUID projectId;

    @Column(name = "task_id", nullable = false)
    private UUID taskId;

    @Column(name = "cost_date", nullable = false)
    private LocalDate costDate;

    @Convert(converter = CostType.Column.class)
    @Column(name = "type", nullable = false)
    private CostType type;

    @Column(name = "description", nullable = false, length = 300)
    private String description;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "billable", nullable = false)
    private boolean billable;

    @Column(name = "bill_amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal billAmount = BigDecimal.ZERO;

    @Convert(converter = CostSource.Column.class)
    @Column(name = "source", nullable = false)
    private CostSource source;

    /** Unique per source document line, so a module sending the same cost twice records it once. */
    @Column(name = "source_key", length = 100)
    private String sourceKey;

    @Column(name = "invoice_number", length = 30)
    private String invoiceNumber;

    protected ProjectCost() { }

    /** key: null when typed in. */
    public record Origin(CostSource source, String key) { }

    public static ProjectCost create(Project project, ProjectTask task, LocalDate date, CostType type, String description, BigDecimal amount, boolean billable, BigDecimal markupPercent,
                                     Origin origin) {
        if (unfit(description, 300) || amount.signum() == 0 || !fits(amount, 2) || markupPercent.signum() < 0 || markupPercent.compareTo(MOST_MARKUP) > 0 || longer(origin.key(), 100)) {
            throw PrjErrors.invalid("Type, description (up to 300), a non-zero amount in cents and a markup from 0 to 1000% are required.").toException();
        }
        var cost = new ProjectCost();
        cost.projectId = project.getId();
        cost.taskId = task.getId();
        cost.costDate = date;
        cost.type = type;
        cost.description = description.trim();
        cost.amount = amount;
        cost.billable = billable && project.getBilling() == BillingMethod.TimeAndMaterials;
        cost.billAmount = cost.billable ? amount.multiply(HUNDRED.add(markupPercent)).divide(HUNDRED, 2, RoundingMode.HALF_UP) : BigDecimal.ZERO;
        cost.source = origin.source();
        cost.sourceKey = clean(origin.key());
        return cost;
    }

    public void invoiced(String number) { invoiceNumber = number; }

    /** Its invoice was rejected: it can be billed again. */
    public void free() { invoiceNumber = null; }

    public UUID getProjectId() { return projectId; }

    public UUID getTaskId() { return taskId; }

    public LocalDate getCostDate() { return costDate; }

    public CostType getType() { return type; }

    public String getDescription() { return description; }

    public BigDecimal getAmount() { return amount; }

    public boolean isBillable() { return billable; }

    public BigDecimal getBillAmount() { return billAmount; }

    public CostSource getSource() { return source; }

    public String getSourceKey() { return sourceKey; }

    public String getInvoiceNumber() { return invoiceNumber; }
}
