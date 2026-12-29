package com.zen36.sales.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/**
 * Bills what was delivered and not yet invoiced, at the order price. Not approved here: it becomes an invoice in receivables (reference = this number),
 * and finance approves that ("fin.ar_invoice").
 */
@Entity
@Table(name = "sales_invoices", schema = "sales")
public class SalesInvoice extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "invoice_date", nullable = false)
    private LocalDate invoiceDate;

    @Column(name = "ar_invoice_id", nullable = false)
    private UUID arInvoiceId;

    @Column(name = "ar_invoice_number", nullable = false, length = 20)
    private String arInvoiceNumber;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("orderLineNo")
    private List<SalesInvoiceLine> lines = new ArrayList<>();

    protected SalesInvoice() { }

    public static SalesInvoice create(String number, SalesOrder order, LocalDate invoiceDate, List<LineQuantity> quantities) {
        var checked = LineQuantity.checked(quantities);
        order.checkInvoice(checked);
        var invoice = new SalesInvoice();
        invoice.number = number;
        invoice.orderId = order.getId();
        invoice.orderNumber = order.getNumber();
        invoice.customerCode = order.getCustomerCode();
        invoice.invoiceDate = invoiceDate;
        checked.forEach(q -> invoice.lines.add(new SalesInvoiceLine(invoice, q, order.line(q.lineNo()).getUnitPrice())));
        return invoice;
    }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public void linkArInvoice(UUID id, String number, BigDecimal gross) {
        arInvoiceId = id;
        arInvoiceNumber = number;
        grossTotal = gross;
    }

    public List<SalesInvoiceLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public String getCustomerCode() { return customerCode; }

    public LocalDate getInvoiceDate() { return invoiceDate; }

    public UUID getArInvoiceId() { return arInvoiceId; }

    public String getArInvoiceNumber() { return arInvoiceNumber; }

    public BigDecimal getGrossTotal() { return grossTotal; }
}
