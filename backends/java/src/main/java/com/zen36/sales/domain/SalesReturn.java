package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.PostableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.function.Predicate;
import org.hibernate.annotations.SQLRestriction;

/**
 * Goods (or services) of one delivery taken back (approval per policy "sales.return"). What was invoiced is credited on that sales invoice through a
 * credit note, which finance approves; what was not invoiced yet is no longer invoiced. Good stock goes back at the cost it left with. A replacement is
 * a new order.
 */
@Entity
@Table(name = "sales_returns", schema = "sales")
@SQLRestriction("is_deleted = false")
public class SalesReturn extends PostableEntity {

    public static final String RECORD_TYPE = "sales.return";

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "delivery_id", nullable = false)
    private UUID deliveryId;

    @Column(name = "delivery_number", nullable = false, length = 20)
    private String deliveryNumber;

    /** The sales invoice to credit; null when what comes back was not invoiced yet. */
    @Column(name = "invoice_id")
    private UUID invoiceId;

    @Column(name = "invoice_number", length = 20)
    private String invoiceNumber;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "reason", nullable = false, length = 200)
    private String reason;

    @Column(name = "credit_note_id")
    private UUID creditNoteId;

    @Column(name = "credit_note_number", length = 20)
    private String creditNoteNumber;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("orderLineNo")
    private List<SalesReturnLine> lines = new ArrayList<>();

    protected SalesReturn() { }

    /** invoice: may be null; earlier: the posted returns of the same order. */
    public static SalesReturn create(String number, SalesOrder order, Delivery delivery, SalesInvoice invoice, LocalDate date, String reason, List<LineQuantity> quantities,
                                     List<SalesReturn> earlier) {
        var checked = LineQuantity.checked(quantities);
        if (unfit(reason, 200)) {
            throw SalesErrors.RETURN_REASON_REQUIRED.toException();
        }
        if (!delivery.isPosted()) {
            throw SalesErrors.notDelivered(delivery.getNumber()).toException();
        }
        if (date.isBefore(delivery.getDate()) || invoice != null && date.isBefore(invoice.getInvoiceDate())) {
            throw SalesErrors.RETURN_TOO_EARLY.toException();
        }
        var made = new SalesReturn();
        made.number = number;
        made.orderId = order.getId();
        made.orderNumber = order.getNumber();
        made.customerCode = order.getCustomerCode();
        made.deliveryId = delivery.getId();
        made.deliveryNumber = delivery.getNumber();
        made.invoiceId = invoice == null ? null : invoice.getId();
        made.invoiceNumber = invoice == null ? null : invoice.getNumber();
        made.date = date;
        made.reason = reason.trim();
        for (var q : checked) {
            var line = order.line(q.lineNo());
            if (q.quantity().signum() <= 0 || !fits(q.quantity(), 4)) {
                throw SalesErrors.lineInvalid(q.lineNo()).toException();
            }
            made.lines.add(new SalesReturnLine(made, line, q));
        }
        made.checkFits(order, delivery, invoice, earlier);
        return made;
    }

    /** Not more than was delivered and did not come back before; and not more than was invoiced (or, without an invoice, not invoiced). */
    public void checkFits(SalesOrder order, Delivery delivery, SalesInvoice invoice, List<SalesReturn> earlier) {
        for (var line : lines) {
            var lineNo = line.getOrderLineNo();
            var left = delivery.getLines().stream().filter(l -> l.getOrderLineNo() == lineNo).map(DeliveryLine::getQuantity).reduce(BigDecimal.ZERO, BigDecimal::add)
                .subtract(returned(earlier, r -> r.deliveryId.equals(deliveryId), lineNo));
            if (line.getQuantity().compareTo(left) > 0) {
                throw SalesErrors.overReturn(delivery.getNumber(), lineNo, left).toException();
            }
            if (invoice == null) {
                var open = order.line(lineNo).toInvoice();
                if (line.getQuantity().compareTo(open) > 0) {
                    throw SalesErrors.returnNeedsInvoice(order.getNumber(), lineNo, open).toException();
                }
                continue;
            }
            var billed = invoice.getLines().stream().filter(l -> l.getOrderLineNo() == lineNo).map(SalesInvoiceLine::getQuantity).reduce(BigDecimal.ZERO, BigDecimal::add)
                .subtract(returned(earlier, r -> invoice.getId().equals(r.invoiceId), lineNo));
            if (line.getQuantity().compareTo(billed) > 0) {
                throw SalesErrors.overCredit(invoice.getNumber(), lineNo, billed).toException();
            }
        }
    }

    private static BigDecimal returned(List<SalesReturn> returns, Predicate<SalesReturn> which, int lineNo) {
        return returns.stream().filter(which).flatMap(r -> r.lines.stream()).filter(l -> l.getOrderLineNo() == lineNo).map(SalesReturnLine::getQuantity)
            .reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    public void linkCreditNote(UUID id, String number) {
        creditNoteId = id;
        creditNoteNumber = number;
    }

    public String sourceKey() { return sourceKey("sales:rt:"); }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public List<SalesReturnLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public String getCustomerCode() { return customerCode; }

    public UUID getDeliveryId() { return deliveryId; }

    public String getDeliveryNumber() { return deliveryNumber; }

    public UUID getInvoiceId() { return invoiceId; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public LocalDate getDate() { return date; }

    public String getReason() { return reason; }

    public UUID getCreditNoteId() { return creditNoteId; }

    public String getCreditNoteNumber() { return creditNoteNumber; }
}
