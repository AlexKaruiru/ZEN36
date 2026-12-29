package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.util.UUID;

/** An order on the visit for a service: lab and imaging get a result (then verified), pharmacy is dispensed from stock, the rest is done. Charged when ordered
 * (pharmacy when dispensed); cancelling an unbilled order removes its charge. */
@Entity
@Table(name = "orders", schema = "hms")
public class ClinicalOrder extends AuditableEntity {

    private static final BigDecimal MOST = BigDecimal.valueOf(10_000);

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Column(name = "service_id", nullable = false)
    private UUID serviceId;

    @Convert(converter = Department.Column.class)
    @Column(name = "department", nullable = false)
    private Department department;

    @Column(name = "quantity", nullable = false, precision = 18, scale = 3)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "instructions", length = 1000)
    private String instructions;

    @Column(name = "ordered_by", nullable = false, length = 100)
    private String orderedBy;

    @Column(name = "ordered_at", nullable = false)
    private OffsetDateTime orderedAt;

    @Convert(converter = OrderStatus.Column.class)
    @Column(name = "status", nullable = false)
    private OrderStatus status;

    @Column(name = "result", length = 4000)
    private String result;

    @Column(name = "abnormal")
    private Boolean abnormal;

    @Column(name = "result_by", length = 100)
    private String resultBy;

    @Column(name = "result_at")
    private OffsetDateTime resultAt;

    @Column(name = "verified_by", length = 100)
    private String verifiedBy;

    @Column(name = "verified_at")
    private OffsetDateTime verifiedAt;

    @Column(name = "stock_document", length = 30)
    private String stockDocument;

    protected ClinicalOrder() { }

    public ClinicalOrder(UUID visitId, MedicalService service, BigDecimal quantity, String instructions, String by, OffsetDateTime at) {
        if (quantity.signum() <= 0 || quantity.compareTo(MOST) > 0 || !fits(quantity, 3) || longer(clean(instructions), 1000) || service.getDepartment() == Department.Ward) {
            throw HmsErrors.invalid("Order: quantity above 0 (3 decimals), instructions up to 1000 characters; bed days are charged on discharge.").toException();
        }
        this.visitId = visitId;
        this.serviceId = service.getId();
        this.department = service.getDepartment();
        this.quantity = quantity;
        this.instructions = clean(instructions);
        this.orderedBy = by;
        this.orderedAt = at;
        this.status = OrderStatus.Ordered;
    }

    private boolean needsResult() { return department == Department.Laboratory || department == Department.Imaging; }

    private static void checkState(boolean fits, String message) {
        if (!fits) {
            throw HmsErrors.rule("order_state", message).toException();
        }
    }

    private void finish(OrderStatus to, String by, OffsetDateTime at) {
        status = to;
        resultBy = by;
        resultAt = at;
    }

    public void record(String text, boolean isAbnormal, String by, OffsetDateTime at) {
        checkState(needsResult() && (status == OrderStatus.Ordered || status == OrderStatus.Resulted), "Only lab and imaging orders not yet verified take a result.");
        if (unfit(text, 4000)) {
            throw HmsErrors.invalid("Result: 1 to 4000 characters.").toException();
        }
        result = text.strip();
        abnormal = isAbnormal;
        finish(OrderStatus.Resulted, by, at);
    }

    /** A second person confirms the result before the clinician acts on it. */
    public void verify(String by, OffsetDateTime at) {
        checkState(status == OrderStatus.Resulted, "Only a resulted order can be verified.");
        if (by.equalsIgnoreCase(resultBy)) {
            throw HmsErrors.samePerson().toException();
        }
        status = OrderStatus.Verified;
        verifiedBy = by;
        verifiedAt = at;
    }

    public void checkDispensable() { checkState(department == Department.Pharmacy && status == OrderStatus.Ordered, "Only an open pharmacy order can be dispensed."); }

    public void dispensed(String document, String by, OffsetDateTime at) {
        checkDispensable();
        stockDocument = document;
        finish(OrderStatus.Dispensed, by, at);
    }

    public void done(String by, OffsetDateTime at) {
        checkState(!needsResult() && department != Department.Pharmacy && status == OrderStatus.Ordered, "Lab, imaging and pharmacy orders finish through results or dispensing.");
        finish(OrderStatus.Done, by, at);
    }

    public void cancel() {
        checkState(status == OrderStatus.Ordered, "Only an order not yet worked on can be cancelled.");
        status = OrderStatus.Cancelled;
    }

    public UUID getVisitId() { return visitId; }

    public UUID getServiceId() { return serviceId; }

    public Department getDepartment() { return department; }

    public BigDecimal getQuantity() { return quantity; }

    public String getInstructions() { return instructions; }

    public String getOrderedBy() { return orderedBy; }

    public OffsetDateTime getOrderedAt() { return orderedAt; }

    public OrderStatus getStatus() { return status; }

    public String getResult() { return result; }

    public Boolean getAbnormal() { return abnormal; }

    public String getResultBy() { return resultBy; }

    public OffsetDateTime getResultAt() { return resultAt; }

    public String getVerifiedBy() { return verifiedBy; }

    public OffsetDateTime getVerifiedAt() { return verifiedAt; }

    public String getStockDocument() { return stockDocument; }
}
