package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** A customer invoice in the customer's currency; maker-checker ("fin.ar_invoice"). It posts when it becomes Approved, at the rate of its date, which it keeps. */
@Entity
@Table(name = "ar_invoices", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class ArInvoice extends ApprovableEntity implements OpenDocument {

    public static final String RECORD_TYPE = "fin.ar_invoice";

    public record LineSpec(String description, String incomeAccountCode, BigDecimal quantity, BigDecimal unitPrice, String taxCode, BigDecimal net, BigDecimal tax) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "customer_id", nullable = false)
    private UUID customerId;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "invoice_date", nullable = false)
    private LocalDate invoiceDate;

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
    private List<ArInvoiceLine> lines = new ArrayList<>();

    protected ArInvoice() { }

    public static ArInvoice create(String number, Customer customer, LocalDate invoiceDate, String reference, String description, List<LineSpec> lines) {
        if (!customer.isActive()) {
            throw LedgerErrors.customerInactive(customer.getCode()).toException();
        }
        if (Rules.blank(description)) {
            throw LedgerErrors.INVOICE_DESCRIPTION_REQUIRED.toException();
        }
        if (lines.isEmpty()) {
            throw LedgerErrors.INVOICE_NEEDS_LINES.toException();
        }
        var invoice = new ArInvoice();
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            if (l.quantity().signum() <= 0 || l.unitPrice().signum() < 0 || l.net().signum() < 0 || l.tax().signum() < 0 || Rules.blank(l.description())
                || Rules.blank(l.incomeAccountCode())) {
                throw LedgerErrors.invoiceLineInvalid(i + 1).toException();
            }
            invoice.lines.add(new ArInvoiceLine(invoice, i + 1, l));
        }
        invoice.number = number;
        invoice.customerId = customer.getId();
        invoice.customerCode = customer.getCode();
        invoice.invoiceDate = invoiceDate;
        invoice.dueDate = invoiceDate.plusDays(customer.getPaymentTermsDays());
        invoice.currencyCode = customer.getCurrencyCode();
        invoice.reference = Rules.clean(reference);
        invoice.description = description.trim();
        invoice.netTotal = Rules.sum(lines, LineSpec::net);
        invoice.taxTotal = Rules.sum(lines, LineSpec::tax);
        invoice.grossTotal = invoice.netTotal.add(invoice.taxTotal);
        invoice.amountPaid = BigDecimal.ZERO;
        if (invoice.grossTotal.signum() <= 0) {
            throw LedgerErrors.INVOICE_ZERO.toException();
        }
        return invoice;
    }

    public void setSource(String module) { sourceModule = module; }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(ArInvoice copy, Runnable flush) {
        if (sourceModule != null) {
            throw LedgerErrors.fromOtherModule(number).toException();
        }
        checkCanCorrect();
        lines.clear();
        flush.run();
        customerId = copy.customerId;
        customerCode = copy.customerCode;
        invoiceDate = copy.invoiceDate;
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
    public UUID partyId() { return customerId; }

    @Override
    public LocalDate date() { return invoiceDate; }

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
            throw LedgerErrors.invoiceNotPostable(number).toException();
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
            throw LedgerErrors.invoiceNotPosted(number).toException();
        }
        if (amount.signum() <= 0 || amount.compareTo(outstanding()) > 0) {
            throw LedgerErrors.allocationTooLarge(number, outstanding()).toException();
        }
    }

    public String getNumber() { return number; }
    public UUID getCustomerId() { return customerId; }
    public String getCustomerCode() { return customerCode; }
    public LocalDate getInvoiceDate() { return invoiceDate; }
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
    public List<ArInvoiceLine> getLines() { return lines; }
}
