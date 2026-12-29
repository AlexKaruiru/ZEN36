package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Function;
import org.hibernate.annotations.SQLRestriction;

/**
 * A price offer (approval per policy "sales.quote") to a customer, or to somebody who is not one yet. Nothing is booked or reserved. An order is made
 * from it at these prices; when that order is rejected or cancelled the quote is open again.
 */
@Entity
@Table(name = "sales_quotes", schema = "sales")
@SQLRestriction("is_deleted = false")
public class SalesQuote extends ApprovableEntity {

    public static final String RECORD_TYPE = "sales.quote";

    /** customerCode: null when it is not a customer yet. */
    public record Party(String customerCode, String name, String currencyCode) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    /** Null: not a customer yet. */
    @Column(name = "customer_code", length = 20)
    private String customerCode;

    @Column(name = "customer_name", nullable = false, length = 200)
    private String customerName;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "quote_date", nullable = false)
    private LocalDate quoteDate;

    /** The last day it can be accepted. */
    @Column(name = "valid_until", nullable = false)
    private LocalDate validUntil;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "notes", length = 500)
    private String notes;

    @Enumerated(EnumType.STRING)
    @Column(name = "outcome", nullable = false, length = 20)
    private QuoteOutcome outcome = QuoteOutcome.Open;

    @Column(name = "decline_reason", length = 200)
    private String declineReason;

    @Column(name = "order_id")
    private UUID orderId;

    @Column(name = "order_number", length = 20)
    private String orderNumber;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal = BigDecimal.ZERO;

    /** With the tax rates of the day it was made; the invoice works out its own. */
    @Column(name = "tax_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal taxTotal = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<SalesQuoteLine> lines = new ArrayList<>();

    protected SalesQuote() { }

    public static SalesQuote create(String number, Party to, LocalDate quoteDate, LocalDate validUntil, String reference, String notes, List<LinePrice.Input> inputs, int decimals) {
        if (inputs.isEmpty() || inputs.size() > SalesOrder.MAX_LINES) {
            throw SalesErrors.LINES_REQUIRED.toException();
        }
        if (validUntil.isBefore(quoteDate)) {
            throw SalesErrors.VALID_UNTIL_INVALID.toException();
        }
        if (unfit(to.name(), 200)) {
            throw SalesErrors.QUOTE_NEEDS_NAME.toException();
        }
        if (longer(clean(reference), 50) || longer(clean(notes), 500)) {
            throw SalesErrors.REFERENCE_TOO_LONG.toException();
        }
        var quote = new SalesQuote();
        quote.number = number;
        quote.customerCode = to.customerCode();
        quote.customerName = to.name().trim();
        quote.currencyCode = to.currencyCode();
        quote.quoteDate = quoteDate;
        quote.validUntil = validUntil;
        quote.reference = clean(reference);
        quote.notes = clean(notes);
        for (var l : inputs) {
            var lineNo = quote.lines.size() + 1;
            quote.lines.add(new SalesQuoteLine(quote, lineNo, LinePrice.check(l, lineNo, decimals)));
        }
        quote.netTotal = quote.lines.stream().map(SalesQuoteLine::getNet).reduce(BigDecimal.ZERO, BigDecimal::add);
        return quote;
    }

    /** taxOf: a line's tax at the rates of today. */
    public void setTax(Function<SalesQuoteLine, BigDecimal> taxOf) {
        lines.forEach(l -> l.setTax(taxOf.apply(l)));
        taxTotal = lines.stream().map(SalesQuoteLine::getTax).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(SalesQuote copy, Runnable flush) {
        checkCanCorrect();
        lines.clear();
        flush.run();
        customerCode = copy.customerCode;
        customerName = copy.customerName;
        currencyCode = copy.currencyCode;
        quoteDate = copy.quoteDate;
        validUntil = copy.validUntil;
        reference = copy.reference;
        notes = copy.notes;
        netTotal = copy.netTotal;
        taxTotal = copy.taxTotal;
        copy.lines.forEach(l -> lines.add(l.of(this)));
        markEdited();
    }

    private void checkOpen() {
        if (!isApproved() || outcome != QuoteOutcome.Open) {
            throw SalesErrors.quoteNotOpen(number).toException();
        }
    }

    /** Accepted: this order was made from it. */
    void order(SalesOrder order, LocalDate today) {
        checkOpen();
        if (validUntil.isBefore(today)) {
            throw SalesErrors.quoteExpired(number, validUntil).toException();
        }
        if (customerCode != null && !customerCode.equals(order.getCustomerCode()) || !currencyCode.equals(order.getCurrencyCode())) {
            throw SalesErrors.quoteForOther(number, customerCode != null ? customerCode : customerName, currencyCode).toException();
        }
        outcome = QuoteOutcome.Ordered;
        orderId = order.getId();
        orderNumber = order.getNumber();
    }

    /** Its order came to nothing. */
    public void reopen(UUID order) {
        if (order.equals(orderId)) {
            outcome = QuoteOutcome.Open;
            orderId = null;
            orderNumber = null;
        }
    }

    public void decline(String reason) {
        if (unfit(reason, 200)) {
            throw SalesErrors.DECLINE_REASON_REQUIRED.toException();
        }
        checkOpen();
        outcome = QuoteOutcome.Declined;
        declineReason = reason.trim();
    }

    /** The same prices for longer. */
    public void extend(LocalDate until, LocalDate today) {
        checkOpen();
        if (!until.isAfter(validUntil) || until.isBefore(today)) {
            throw SalesErrors.VALID_UNTIL_INVALID.toException();
        }
        validUntil = until;
    }

    public List<SalesQuoteLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public String getCustomerCode() { return customerCode; }

    public String getCustomerName() { return customerName; }

    public String getCurrencyCode() { return currencyCode; }

    public LocalDate getQuoteDate() { return quoteDate; }

    public LocalDate getValidUntil() { return validUntil; }

    public String getReference() { return reference; }

    public String getNotes() { return notes; }

    public QuoteOutcome getOutcome() { return outcome; }

    public String getDeclineReason() { return declineReason; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public BigDecimal getNetTotal() { return netTotal; }

    public BigDecimal getTaxTotal() { return taxTotal; }
}
