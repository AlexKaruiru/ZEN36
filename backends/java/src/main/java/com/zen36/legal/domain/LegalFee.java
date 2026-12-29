package com.zen36.legal.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** A lawyer's invoice for a case or contract, booked as a supplier bill (reference = this number; finance approves the bill). */
@Entity
@Table(name = "legal_fees", schema = "legal")
public class LegalFee extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "case_id")
    private UUID caseId;

    @Column(name = "contract_id")
    private UUID contractId;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "supplier_invoice_number", nullable = false, length = 50)
    private String supplierInvoiceNumber;

    @Column(name = "invoice_date", nullable = false)
    private LocalDate invoiceDate;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "expense_account_code", nullable = false, length = 20)
    private String expenseAccountCode;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @Column(name = "bill_id", nullable = false)
    private UUID billId;

    @Column(name = "bill_number", nullable = false, length = 20)
    private String billNumber;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal = BigDecimal.ZERO;

    protected LegalFee() { }

    /** For one case or one contract; account: the expense account. */
    public record Invoice(UUID caseId, UUID contractId, String supplierCode, String supplierInvoiceNumber, LocalDate date, String description, BigDecimal amount, String account, String taxCode) { }

    public LegalFee(String number, Invoice i) {
        if (i.caseId() == null == (i.contractId() == null)) {
            throw LegalErrors.FEE_TARGET_REQUIRED.toException();
        }
        if (unfit(i.supplierInvoiceNumber(), 50) || unfit(i.description(), 200) || longer(clean(i.taxCode()), 20)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (i.amount().signum() <= 0 || !fits(i.amount(), 2)) {
            throw LegalErrors.AMOUNT_INVALID.toException();
        }
        this.number = number;
        caseId = i.caseId();
        contractId = i.contractId();
        supplierCode = i.supplierCode();
        supplierInvoiceNumber = i.supplierInvoiceNumber().trim();
        invoiceDate = i.date();
        description = i.description().trim();
        amount = i.amount();
        expenseAccountCode = i.account();
        taxCode = clean(i.taxCode()) == null ? null : code(i.taxCode());
    }

    public void linkBill(UUID bill, String numberOfBill, BigDecimal gross) {
        billId = bill;
        billNumber = numberOfBill;
        grossTotal = gross;
    }

    public String getNumber() { return number; }

    public UUID getCaseId() { return caseId; }

    public UUID getContractId() { return contractId; }

    public String getSupplierCode() { return supplierCode; }

    public String getSupplierInvoiceNumber() { return supplierInvoiceNumber; }

    public LocalDate getInvoiceDate() { return invoiceDate; }

    public String getDescription() { return description; }

    public BigDecimal getAmount() { return amount; }

    public String getExpenseAccountCode() { return expenseAccountCode; }

    public String getTaxCode() { return taxCode; }

    public UUID getBillId() { return billId; }

    public String getBillNumber() { return billNumber; }

    public BigDecimal getGrossTotal() { return grossTotal; }
}
