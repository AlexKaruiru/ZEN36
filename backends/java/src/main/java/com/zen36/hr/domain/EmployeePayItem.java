package com.zen36.hr.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A pay item of one employee. */
@Entity
@Table(name = "employee_pay_items", schema = "hr")
public class EmployeePayItem {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "employee_id", nullable = false)
    private Employee parent;

    @Column(name = "pay_item_code", nullable = false, length = 20)
    private String payItemCode;

    @Column(name = "amount", precision = 19, scale = 4)
    private BigDecimal amount;

    protected EmployeePayItem() { }

    EmployeePayItem(Employee employee, String payItemCode, BigDecimal amount) {
        parent = employee;
        this.payItemCode = payItemCode;
        this.amount = amount;
    }

    void setAmount(BigDecimal amount) { this.amount = amount; }

    public UUID getId() { return id; }

    public String getPayItemCode() { return payItemCode; }

    public BigDecimal getAmount() { return amount; }
}
