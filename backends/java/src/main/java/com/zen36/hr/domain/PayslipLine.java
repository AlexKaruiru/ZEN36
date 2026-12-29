package com.zen36.hr.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One earning, deduction or employer cost on a payslip. */
@Entity
@Table(name = "payslip_lines", schema = "hr")
public class PayslipLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "payslip_id", nullable = false)
    private Payslip parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "pay_item_code", nullable = false, length = 20)
    private String payItemCode;

    @Column(name = "pay_item_name", nullable = false, length = 200)
    private String payItemName;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private PayItemKind kind;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "expense_account_code", length = 20)
    private String expenseAccountCode;

    @Column(name = "liability_account_code", length = 20)
    private String liabilityAccountCode;

    protected PayslipLine() { }

    /** For what was not given back; no pay item can have it (codes have no dot). */
    public static final String CHARGE_CODE = "NOT.RETURNED";

    PayslipLine(PayCharge charge, BigDecimal amount) {
        payItemCode = CHARGE_CODE;
        payItemName = charge.name();
        kind = PayItemKind.Deduction;
        this.amount = amount;
        liabilityAccountCode = charge.accountCode();
    }

    PayslipLine(PayItem item, BigDecimal amount) {
        payItemCode = item.getCode();
        payItemName = item.getName();
        kind = item.getKind();
        this.amount = amount;
        expenseAccountCode = item.getExpenseAccountCode();
        liabilityAccountCode = item.getLiabilityAccountCode();
    }

    PayslipLine of(Payslip slip, int no) {
        parent = slip;
        lineNo = no;
        return this;
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getPayItemCode() { return payItemCode; }

    public String getPayItemName() { return payItemName; }

    public PayItemKind getKind() { return kind; }

    public BigDecimal getAmount() { return amount; }

    public String getExpenseAccountCode() { return expenseAccountCode; }

    public String getLiabilityAccountCode() { return liabilityAccountCode; }
}
