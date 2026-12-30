package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** A supplier bill (their invoice to us) in the supplier's currency; maker-checker ("fin.ap_bill"). It posts when it becomes Approved, at the rate of its date, which it keeps. */
@Entity
@Table(name = "ap_bills", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class ApBill extends ApprovableEntity implements OpenDocument {

    public static final String RECORD_TYPE = "fin.ap_bill";

    public record LineSpec(String description, String expenseAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net, BigDecimal tax,
                           BigDecimal baseNet) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    /** The supplier's own number, unique per supplier, so the same invoice cannot be booked twice. */
    @Column(name = "supplier_invoice_number", nullable = false, length = 50)
    private String supplierInvoiceNumber;

    @Column(name = "supplier_id", nullable = false)
    private UUID supplierId;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "bill_date", nullable = false)
    private LocalDate billDate;

    @Column(name = "due_date", nullable = false)
    private LocalDate dueDate;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal;

    @Column(name = "tax_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal taxTotal;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal;

    @Column(name = "amount_paid", nullable = false, precision = 19, scale = 4)
    private BigDecimal amountPaid;

    /** Total of the posted credit (debit) notes made for it. */
    @Column(name = "amount_credited", nullable = false, precision = 19, scale = 4)
    private BigDecimal amountCredited = BigDecimal.ZERO;

    /** Set when another module made it: its content belongs to a record there and is not corrected here. */
    @Column(name = "source_module", length = 20)
    private String sourceModule;

    @Column(name = "exchange_rate", precision = 18, scale = 8)
    private BigDecimal exchangeRate;

    @Column(name = "rate_date")
    private LocalDate rateDate;

    @Column(name = "journal_id")
    private UUID journalId;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<ApBillLine> lines = new ArrayList<>();

    protected ApBill() { }

    public static ApBill create(String number, Supplier supplier, String supplierInvoiceNumber, LocalDate billDate, String reference, String description, List<LineSpec> lines) {
        if (!supplier.isActive()) {
            throw LedgerErrors.supplierInactive(supplier.getCode()).toException();
        }
        if (Rules.blank(supplierInvoiceNumber) || supplierInvoiceNumber.trim().length() > 50) {
            throw LedgerErrors.SUPPLIER_INVOICE_NUMBER_REQUIRED.toException();
        }
        if (Rules.blank(description)) {
            throw LedgerErrors.BILL_DESCRIPTION_REQUIRED.toException();
        }
        if (lines.isEmpty()) {
            throw LedgerErrors.BILL_NEEDS_LINES.toException();
        }
        var bill = new ApBill();
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            if (l.quantity().signum() <= 0 || l.unitPrice().signum() < 0 || l.net().signum() < 0 || l.tax().signum() < 0 || Rules.blank(l.description())
                || Rules.blank(l.expenseAccountCode())) {
                throw LedgerErrors.billLineInvalid(i + 1).toException();
            }
            bill.lines.add(new ApBillLine(bill, i + 1, l));
        }
        bill.number = number;
        bill.supplierInvoiceNumber = supplierInvoiceNumber.trim();
        bill.supplierId = supplier.getId();
        bill.supplierCode = supplier.getCode();
        bill.billDate = billDate;
        bill.dueDate = billDate.plusDays(supplier.getPaymentTermsDays());
        bill.currencyCode = supplier.getCurrencyCode();
        bill.reference = Rules.clean(reference);
        bill.description = description.trim();
        bill.netTotal = Rules.sum(lines, LineSpec::net);
        bill.taxTotal = Rules.sum(lines, LineSpec::tax);
        bill.grossTotal = bill.netTotal.add(bill.taxTotal);
        bill.amountPaid = BigDecimal.ZERO;
        if (bill.grossTotal.signum() <= 0) {
            throw LedgerErrors.BILL_ZERO.toException();
        }
        return bill;
    }

    public void setSource(String module) { sourceModule = module; }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(ApBill copy, Runnable flush) {
        if (sourceModule != null) {
            throw LedgerErrors.fromOtherModule(number).toException();
        }
        checkCanCorrect();
        lines.clear();
        flush.run();
        supplierId = copy.supplierId;
        supplierCode = copy.supplierCode;
        supplierInvoiceNumber = copy.supplierInvoiceNumber;
        billDate = copy.billDate;
        dueDate = copy.dueDate;
        currencyCode = copy.currencyCode;
        reference = copy.reference;
        description = copy.description;
        netTotal = copy.netTotal;
        taxTotal = copy.taxTotal;
        grossTotal = copy.grossTotal;
        copy.lines.forEach(l -> lines.add(l.of(this)));
        markEdited();
    }

    @Override
    public UUID partyId() { return supplierId; }

    @Override
    public LocalDate date() { return billDate; }

    @Override
    public void addCredited(BigDecimal amount) {
        var left = grossTotal.subtract(amountCredited);
        if (amount.signum() <= 0 || amount.compareTo(left) > 0) {
            throw LedgerErrors.noteTooLarge(number, left).toException();
        }
        amountCredited = amountCredited.add(amount);
    }

    public void markPosted(UUID journal, BigDecimal rate, LocalDate dateOfRate) {
        if (!isApproved() || isPosted()) {
            throw LedgerErrors.billNotPostable(number).toException();
        }
        journalId = journal;
        exchangeRate = rate;
        rateDate = dateOfRate;
    }

    public boolean isPosted() { return journalId != null; }

    public BigDecimal outstanding() { return grossTotal.subtract(amountPaid); }

    public void applyPayment(BigDecimal amount) {
        checkPayment(amount);
        amountPaid = amountPaid.add(amount);
    }

    public void checkPayment(BigDecimal amount) {
        if (!isPosted()) {
            throw LedgerErrors.billNotPosted(number).toException();
        }
        if (amount.signum() <= 0 || amount.compareTo(outstanding()) > 0) {
            throw LedgerErrors.allocationTooLarge(number, outstanding()).toException();
        }
    }

    public String getNumber() { return number; }
    public String getSupplierInvoiceNumber() { return supplierInvoiceNumber; }
    public UUID getSupplierId() { return supplierId; }
    public String getSupplierCode() { return supplierCode; }
    public LocalDate getBillDate() { return billDate; }
    public LocalDate getDueDate() { return dueDate; }
    public String getCurrencyCode() { return currencyCode; }
    public String getReference() { return reference; }
    public String getDescription() { return description; }
    public BigDecimal getNetTotal() { return netTotal; }
    public BigDecimal getTaxTotal() { return taxTotal; }
    public BigDecimal getGrossTotal() { return grossTotal; }
    public BigDecimal getAmountCredited() { return amountCredited; }
    public String getSourceModule() { return sourceModule; }
    public BigDecimal getAmountPaid() { return amountPaid; }
    public BigDecimal getExchangeRate() { return exchangeRate; }
    public LocalDate getRateDate() { return rateDate; }
    public UUID getJournalId() { return journalId; }
    public List<ApBillLine> getLines() { return lines; }
}
