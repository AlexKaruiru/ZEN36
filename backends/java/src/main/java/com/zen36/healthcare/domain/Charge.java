package com.zen36.healthcare.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** A line on the visit's bill, split between the payer and the patient when charged. */
@Entity
@Table(name = "charges", schema = "hms")
public class Charge extends AuditableEntity {

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Column(name = "service_id", nullable = false)
    private UUID serviceId;

    @Column(name = "order_id")
    private UUID orderId;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "income_account_code", nullable = false, length = 20)
    private String incomeAccountCode;

    @Convert(converter = Department.Column.class)
    @Column(name = "department", nullable = false)
    private Department department;

    @Column(name = "quantity", nullable = false, precision = 18, scale = 3)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 2)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    @Column(name = "payer_share", nullable = false, precision = 19, scale = 2)
    private BigDecimal payerShare = BigDecimal.ZERO;

    @Column(name = "charged_on", nullable = false)
    private LocalDate chargedOn;

    protected Charge() { }

    /** orderId: null for bed days. */
    public Charge(Visit visit, MedicalService service, UUID orderId, BigDecimal quantity, MedicalService.Terms terms, LocalDate on) {
        this.visitId = visit.getId();
        this.serviceId = service.getId();
        this.orderId = orderId;
        this.description = service.getName();
        this.incomeAccountCode = service.getIncomeAccountCode();
        this.department = service.getDepartment();
        this.quantity = quantity;
        this.unitPrice = terms.unitPrice();
        this.payerShare = terms.payerShare();
        this.chargedOn = on;
    }

    public BigDecimal amount() { return HmsErrors.cents(quantity.multiply(unitPrice)); }

    public BigDecimal patientShare() { return amount().subtract(payerShare); }

    public BigDecimal shareOf(BillParty party) { return party == BillParty.Payer ? payerShare : patientShare(); }

    public UUID getVisitId() { return visitId; }

    public UUID getServiceId() { return serviceId; }

    public UUID getOrderId() { return orderId; }

    public String getDescription() { return description; }

    public String getIncomeAccountCode() { return incomeAccountCode; }

    public Department getDepartment() { return department; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public BigDecimal getPayerShare() { return payerShare; }

    public LocalDate getChargedOn() { return chargedOn; }
}
