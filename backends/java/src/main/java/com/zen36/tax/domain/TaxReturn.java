package com.zen36.tax.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** One obligation's return for a month: prepared (worked out again while Draft), filed with the acknowledgement, then paid. */
@Entity
@Table(name = "returns", schema = "tax")
public class TaxReturn extends AuditableEntity {

    @Column(name = "obligation_code", nullable = false, length = 20)
    private String obligationCode;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "month", nullable = false)
    private int month;

    @Convert(converter = ReturnStatus.Column.class)
    @Column(name = "status", nullable = false)
    private ReturnStatus status = ReturnStatus.Draft;

    @Column(name = "taxable_sales", nullable = false, precision = 19, scale = 2)
    private BigDecimal taxableSales;

    @Column(name = "zero_rated_sales", nullable = false, precision = 19, scale = 2)
    private BigDecimal zeroRatedSales;

    @Column(name = "exempt_sales", nullable = false, precision = 19, scale = 2)
    private BigDecimal exemptSales;

    @Column(name = "output_tax", nullable = false, precision = 19, scale = 2)
    private BigDecimal outputTax;

    @Column(name = "taxable_purchases", nullable = false, precision = 19, scale = 2)
    private BigDecimal taxablePurchases;

    @Column(name = "input_tax", nullable = false, precision = 19, scale = 2)
    private BigDecimal inputTax;

    @Column(name = "withholding_credits", nullable = false, precision = 19, scale = 2)
    private BigDecimal withholdingCredits;

    @Column(name = "credit_brought_forward", nullable = false, precision = 19, scale = 2)
    private BigDecimal creditBroughtForward;

    @Column(name = "payable", nullable = false, precision = 19, scale = 2)
    private BigDecimal payable;

    @Column(name = "credit_carried_forward", nullable = false, precision = 19, scale = 2)
    private BigDecimal creditCarriedForward;

    @Column(name = "acknowledgement_no", length = 50)
    private String acknowledgementNo;

    @Column(name = "filed_at")
    private OffsetDateTime filedAt;

    @Column(name = "filed_by", length = 100)
    private String filedBy;

    @Column(name = "payment_reference", length = 50)
    private String paymentReference;

    @Column(name = "paid_on")
    private LocalDate paidOn;

    protected TaxReturn() { }

    public TaxReturn(String obligationCode, int year, int month) {
        this.obligationCode = obligationCode;
        this.year = year;
        this.month = month;
    }

    public static String period(int year, int month) { return "%04d-%02d".formatted(year, month); }

    public String period() { return period(year, month); }

    public VatFigures figures() {
        return new VatFigures(taxableSales, zeroRatedSales, exemptSales, outputTax, taxablePurchases, inputTax, withholdingCredits, creditBroughtForward, payable, creditCarriedForward);
    }

    public void setFigures(VatFigures f) {
        checkDraft();
        taxableSales = f.taxableSales();
        zeroRatedSales = f.zeroRatedSales();
        exemptSales = f.exemptSales();
        outputTax = f.outputTax();
        taxablePurchases = f.taxablePurchases();
        inputTax = f.inputTax();
        withholdingCredits = f.withholdingCredits();
        creditBroughtForward = f.creditBroughtForward();
        payable = f.payable();
        creditCarriedForward = f.creditCarriedForward();
    }

    public void file(String acknowledgement, String by) {
        checkDraft();
        if (unfit(acknowledgement, 50)) {
            throw TaxErrors.invalid("Filing needs the acknowledgement number from the tax authority (up to 50 characters).").toException();
        }
        status = ReturnStatus.Filed;
        acknowledgementNo = acknowledgement.trim();
        filedBy = by;
        filedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    public void pay(String reference, LocalDate on) {
        if (status == ReturnStatus.Draft) {
            throw TaxErrors.returnNotFiled(obligationCode, period()).toException();
        }
        if (status == ReturnStatus.Paid) {
            throw TaxErrors.invalid("The " + obligationCode + " return for " + period() + " is already paid.").toException();
        }
        if (unfit(reference, 50)) {
            throw TaxErrors.invalid("Payment needs its reference (payment registration number, up to 50 characters).").toException();
        }
        status = ReturnStatus.Paid;
        paymentReference = reference.trim();
        paidOn = on;
    }

    private void checkDraft() {
        if (status != ReturnStatus.Draft) {
            throw TaxErrors.returnFiled(obligationCode, period()).toException();
        }
    }

    public String getObligationCode() { return obligationCode; }

    public int getYear() { return year; }

    public int getMonth() { return month; }

    public ReturnStatus getStatus() { return status; }

    public BigDecimal getTaxableSales() { return taxableSales; }

    public BigDecimal getZeroRatedSales() { return zeroRatedSales; }

    public BigDecimal getExemptSales() { return exemptSales; }

    public BigDecimal getOutputTax() { return outputTax; }

    public BigDecimal getTaxablePurchases() { return taxablePurchases; }

    public BigDecimal getInputTax() { return inputTax; }

    public BigDecimal getWithholdingCredits() { return withholdingCredits; }

    public BigDecimal getCreditBroughtForward() { return creditBroughtForward; }

    public BigDecimal getPayable() { return payable; }

    public BigDecimal getCreditCarriedForward() { return creditCarriedForward; }

    public String getAcknowledgementNo() { return acknowledgementNo; }

    public OffsetDateTime getFiledAt() { return filedAt; }

    public String getFiledBy() { return filedBy; }

    public String getPaymentReference() { return paymentReference; }

    public LocalDate getPaidOn() { return paidOn; }
}
