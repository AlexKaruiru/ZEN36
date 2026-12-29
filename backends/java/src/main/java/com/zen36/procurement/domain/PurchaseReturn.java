package com.zen36.procurement.domain;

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
 * Goods (or services) of one goods receipt sent back to the supplier (approval per policy "proc.return"). What was invoiced is debited on that
 * supplier invoice's bill through a debit note, which finance approves; what was not invoiced yet is no longer expected on an invoice. A replacement
 * is a new order.
 */
@Entity
@Table(name = "purchase_returns", schema = "proc")
@SQLRestriction("is_deleted = false")
public class PurchaseReturn extends PostableEntity {

    public static final String RECORD_TYPE = "proc.return";

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "receipt_id", nullable = false)
    private UUID receiptId;

    @Column(name = "receipt_number", nullable = false, length = 20)
    private String receiptNumber;

    /** The supplier invoice to debit; null when what goes back was not invoiced yet. */
    @Column(name = "invoice_id")
    private UUID invoiceId;

    @Column(name = "invoice_number", length = 20)
    private String invoiceNumber;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "reason", nullable = false, length = 200)
    private String reason;

    @Column(name = "debit_note_id")
    private UUID debitNoteId;

    @Column(name = "debit_note_number", length = 20)
    private String debitNoteNumber;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("orderLineNo")
    private List<PurchaseReturnLine> lines = new ArrayList<>();

    protected PurchaseReturn() { }

    /** invoice: may be null; earlier: the posted returns of the same order. */
    public static PurchaseReturn create(String number, PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice invoice, LocalDate date, String reason, List<LineQuantity> quantities,
                                        List<PurchaseReturn> earlier) {
        var checked = LineQuantity.checked(quantities);
        if (unfit(reason, 200)) {
            throw ProcErrors.RETURN_REASON_REQUIRED.toException();
        }
        if (!receipt.isPosted()) {
            throw ProcErrors.notReceived(receipt.getNumber()).toException();
        }
        if (date.isBefore(receipt.getDate()) || invoice != null && date.isBefore(invoice.getInvoiceDate())) {
            throw ProcErrors.RETURN_TOO_EARLY.toException();
        }
        var made = new PurchaseReturn();
        made.number = number;
        made.orderId = order.getId();
        made.orderNumber = order.getNumber();
        made.supplierCode = order.getSupplierCode();
        made.receiptId = receipt.getId();
        made.receiptNumber = receipt.getNumber();
        made.invoiceId = invoice == null ? null : invoice.getId();
        made.invoiceNumber = invoice == null ? null : invoice.getNumber();
        made.date = date;
        made.reason = reason.trim();
        for (var q : checked) {
            var line = order.line(q.lineNo());
            if (q.quantity().signum() <= 0 || !fits(q.quantity(), 4)) {
                throw ProcErrors.lineInvalid(q.lineNo()).toException();
            }
            made.lines.add(new PurchaseReturnLine(made, line, q.quantity()));
        }
        made.checkFits(order, receipt, invoice, earlier);
        return made;
    }

    /** Not more than was received and did not go back before; and not more than was invoiced (or, without an invoice, not invoiced). */
    public void checkFits(PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice invoice, List<PurchaseReturn> earlier) {
        for (var line : lines) {
            var lineNo = line.getOrderLineNo();
            var left = receipt.getLines().stream().filter(l -> l.getOrderLineNo() == lineNo).map(GoodsReceiptLine::getQuantity).reduce(BigDecimal.ZERO, BigDecimal::add)
                .subtract(returned(earlier, r -> r.receiptId.equals(receiptId), lineNo));
            if (line.getQuantity().compareTo(left) > 0) {
                throw ProcErrors.overReturn(receipt.getNumber(), lineNo, left).toException();
            }
            if (invoice == null) {
                var open = order.line(lineNo).toInvoice();
                if (line.getQuantity().compareTo(open) > 0) {
                    throw ProcErrors.returnNeedsInvoice(order.getNumber(), lineNo, open).toException();
                }
                continue;
            }
            var billed = invoice.getLines().stream().filter(l -> l.getOrderLineNo() == lineNo).map(SupplierInvoiceLine::getQuantity).reduce(BigDecimal.ZERO, BigDecimal::add)
                .subtract(returned(earlier, r -> invoice.getId().equals(r.invoiceId), lineNo));
            if (line.getQuantity().compareTo(billed) > 0) {
                throw ProcErrors.overCredit(invoice.getNumber(), lineNo, billed).toException();
            }
        }
    }

    private static BigDecimal returned(List<PurchaseReturn> returns, Predicate<PurchaseReturn> which, int lineNo) {
        return returns.stream().filter(which).flatMap(r -> r.lines.stream()).filter(l -> l.getOrderLineNo() == lineNo).map(PurchaseReturnLine::getQuantity)
            .reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    public void linkDebitNote(UUID id, String number) {
        debitNoteId = id;
        debitNoteNumber = number;
    }

    public String sourceKey() { return sourceKey("proc:rt:"); }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public List<PurchaseReturnLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public String getSupplierCode() { return supplierCode; }

    public UUID getReceiptId() { return receiptId; }

    public String getReceiptNumber() { return receiptNumber; }

    public UUID getInvoiceId() { return invoiceId; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public LocalDate getDate() { return date; }

    public String getReason() { return reason; }

    public UUID getDebitNoteId() { return debitNoteId; }

    public String getDebitNoteNumber() { return debitNoteNumber; }
}
