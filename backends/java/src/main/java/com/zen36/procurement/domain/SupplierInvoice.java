package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/**
 * A supplier invoice matched to a purchase order (3-way: ordered, received, invoiced). Not approved here: it becomes a bill in payables, and finance
 * approves that ("fin.ap_bill"). Stock lines debit goods received not invoiced, clearing what the receipt credited; service lines their expense account.
 */
@Entity
@Table(name = "supplier_invoices", schema = "proc")
public class SupplierInvoice extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "supplier_invoice_number", nullable = false, length = 50)
    private String supplierInvoiceNumber;

    @Column(name = "invoice_date", nullable = false)
    private LocalDate invoiceDate;

    @Column(name = "bill_id", nullable = false)
    private UUID billId;

    @Column(name = "bill_number", nullable = false, length = 20)
    private String billNumber;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("orderLineNo")
    private List<SupplierInvoiceLine> lines = new ArrayList<>();

    protected SupplierInvoice() { }

    public static SupplierInvoice create(String number, PurchaseOrder order, String supplierInvoiceNumber, LocalDate invoiceDate, List<LineQuantity> quantities) {
        if (unfit(supplierInvoiceNumber, 50)) {
            throw ProcErrors.SUPPLIER_INVOICE_NUMBER_REQUIRED.toException();
        }
        var checked = LineQuantity.checked(quantities);
        order.checkInvoice(checked);
        var invoice = new SupplierInvoice();
        invoice.number = number;
        invoice.orderId = order.getId();
        invoice.orderNumber = order.getNumber();
        invoice.supplierCode = order.getSupplierCode();
        invoice.supplierInvoiceNumber = supplierInvoiceNumber.trim();
        invoice.invoiceDate = invoiceDate;
        checked.forEach(q -> invoice.lines.add(new SupplierInvoiceLine(invoice, q)));
        return invoice;
    }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice())).toList(); }

    public void linkBill(UUID id, String number, BigDecimal gross) {
        billId = id;
        billNumber = number;
        grossTotal = gross;
    }

    public List<SupplierInvoiceLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public String getSupplierCode() { return supplierCode; }

    public String getSupplierInvoiceNumber() { return supplierInvoiceNumber; }

    public LocalDate getInvoiceDate() { return invoiceDate; }

    public UUID getBillId() { return billId; }

    public String getBillNumber() { return billNumber; }

    public BigDecimal getGrossTotal() { return grossTotal; }
}
