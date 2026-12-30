package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.UUID;

/** One line of a purchase order, and how much of it was received, invoiced and sent back. */
@Entity
@Table(name = "purchase_order_lines", schema = "proc")
public class PurchaseOrderLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "order_id", nullable = false)
    private PurchaseOrder parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "expense_account_code", length = 20)
    private String expenseAccountCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @Column(name = "net", nullable = false, precision = 19, scale = 4)
    private BigDecimal net = BigDecimal.ZERO;

    @Column(name = "received", nullable = false, precision = 19, scale = 4)
    private BigDecimal received = BigDecimal.ZERO;

    @Column(name = "invoiced", nullable = false, precision = 19, scale = 4)
    private BigDecimal invoiced = BigDecimal.ZERO;

    /** Went back before it was invoiced, so no invoice is expected for it. */
    @Column(name = "returned", nullable = false, precision = 19, scale = 4)
    private BigDecimal returned = BigDecimal.ZERO;

    /** Foreign currency only: what goods received and not invoiced yet were booked at in stock, in the base currency. The bill clears exactly this. */
    @Column(name = "unbilled_value", nullable = false, precision = 19, scale = 4)
    private BigDecimal unbilledValue = BigDecimal.ZERO;

    protected PurchaseOrderLine() { }

    static PurchaseOrderLine create(PurchaseOrder order, int lineNo, PurchaseOrder.LineInput in, int decimals) {
        var item = clean(code(in.itemCode()));
        var account = clean(in.expenseAccountCode());
        if ((item == null) == (account == null) || longer(item, 30) || longer(account, 20) || unfit(in.description(), 200) || in.quantity().signum() <= 0 || !fits(in.quantity(), 4)
            || in.unitPrice().signum() < 0 || !fits(in.unitPrice(), 6) || longer(clean(in.taxCode()), 20)) {
            throw ProcErrors.lineInvalid(lineNo).toException();
        }
        var line = new PurchaseOrderLine();
        line.parent = order;
        line.lineNo = lineNo;
        line.itemCode = item;
        line.expenseAccountCode = account;
        line.description = in.description().trim();
        line.quantity = in.quantity();
        line.unitPrice = in.unitPrice();
        line.taxCode = clean(code(in.taxCode()));
        line.net = in.quantity().multiply(in.unitPrice()).setScale(decimals, RoundingMode.HALF_UP);
        return line;
    }

    /** Moved from a checked copy to the order that is corrected. */
    PurchaseOrderLine of(PurchaseOrder other) {
        parent = other;
        return this;
    }

    public boolean isStock() { return itemCode != null; }

    public BigDecimal toReceive() { return quantity.subtract(received); }

    public BigDecimal toInvoice() { return received.subtract(returned).subtract(invoiced); }

    boolean isDone() { return invoiced.add(returned).compareTo(quantity) == 0; }

    /** The part of the unbilled value that an invoice of this quantity clears; the last one clears all that is left. */
    public BigDecimal valueOf(BigDecimal part, int decimals) {
        return part.compareTo(toInvoice()) >= 0 ? unbilledValue : unbilledValue.multiply(part).divide(toInvoice(), decimals, RoundingMode.HALF_UP);
    }

    void addReceived(BigDecimal more, BigDecimal value) {
        received = received.add(more);
        unbilledValue = unbilledValue.add(value);
    }

    void addInvoiced(BigDecimal more, int decimals) {
        unbilledValue = unbilledValue.subtract(valueOf(more, decimals));
        invoiced = invoiced.add(more);
    }

    void addReturned(BigDecimal more, BigDecimal value) {
        returned = returned.add(more);
        unbilledValue = unbilledValue.subtract(value).max(BigDecimal.ZERO);
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getItemCode() { return itemCode; }

    public String getExpenseAccountCode() { return expenseAccountCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public String getTaxCode() { return taxCode; }

    public BigDecimal getNet() { return net; }

    public BigDecimal getReceived() { return received; }

    public BigDecimal getInvoiced() { return invoiced; }

    public BigDecimal getReturned() { return returned; }
}
