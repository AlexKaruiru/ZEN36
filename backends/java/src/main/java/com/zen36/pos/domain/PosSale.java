package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/**
 * A receipt. Prices are tax-inclusive (shelf prices); net and tax are split per line when sold. clientReference is the till's own id for the sale, so a
 * till that sold offline can sync again without selling twice.
 */
@Entity
@Table(name = "sales", schema = "pos")
public class PosSale extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "shift_id", nullable = false)
    private UUID shiftId;

    @Column(name = "client_reference", nullable = false, length = 100)
    private String clientReference;

    @Column(name = "sold_at", nullable = false)
    private OffsetDateTime soldAt;

    @Column(name = "customer_name", length = 100)
    private String customerName;

    @Column(name = "total", nullable = false, precision = 19, scale = 4)
    private BigDecimal total = BigDecimal.ZERO;

    @Column(name = "change", nullable = false, precision = 19, scale = 4)
    private BigDecimal change = BigDecimal.ZERO;

    @Column(name = "void_reason", length = 500)
    private String voidReason;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private SaleStatus status = SaleStatus.Completed;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<PosSaleLine> lines = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("id")
    private List<PosPayment> payments = new ArrayList<>();

    protected PosSale() { }

    public static PosSale create(String number, Shift shift, String clientReference, OffsetDateTime soldAt, String customerName, List<PosSaleLine> lines, List<PosPayment> payments) {
        if (unfit(clientReference, 100) || longer(clean(customerName), 100)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (lines.isEmpty() || payments.isEmpty()) {
            throw PosErrors.SALE_EMPTY.toException();
        }
        shift.checkOpen();
        var total = lines.stream().map(PosSaleLine::getGross).reduce(BigDecimal.ZERO, BigDecimal::add);
        var paid = payments.stream().map(PosPayment::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
        var change = paid.subtract(total);
        if (change.signum() < 0) {
            throw PosErrors.underpaid(total, paid).toException();
        }
        if (change.compareTo(cash(payments)) > 0) {
            throw PosErrors.changeWithoutCash(change).toException();
        }
        var sale = new PosSale();
        sale.number = number;
        sale.shiftId = shift.getId();
        sale.clientReference = clientReference.trim();
        sale.soldAt = soldAt.withOffsetSameInstant(ZoneOffset.UTC);
        sale.customerName = clean(customerName);
        sale.total = total;
        sale.change = change;
        lines.forEach(l -> sale.lines.add(l.of(sale)));
        payments.forEach(p -> sale.payments.add(p.of(sale)));
        return sale;
    }

    private static BigDecimal cash(List<PosPayment> payments) {
        return payments.stream().filter(p -> p.getKind() == PaymentKind.Cash).map(PosPayment::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    /** Cash that stays in the drawer: cash tendered less change. */
    public BigDecimal cashTaken() { return cash(payments).subtract(change); }

    public boolean isCompleted() { return status == SaleStatus.Completed; }

    /** Only while the shift is open: after cash-up, a refund is a new transaction. */
    public void cancel(Shift shift, String reason) {
        shift.checkOpen();
        if (!isCompleted()) {
            throw PosErrors.saleVoided(number).toException();
        }
        if (unfit(reason, 500)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        status = SaleStatus.Voided;
        voidReason = reason.trim();
    }

    public List<PosSaleLine> getLines() { return lines; }

    public List<PosPayment> getPayments() { return payments; }

    public String getNumber() { return number; }

    public UUID getShiftId() { return shiftId; }

    public String getClientReference() { return clientReference; }

    public OffsetDateTime getSoldAt() { return soldAt; }

    public String getCustomerName() { return customerName; }

    public BigDecimal getTotal() { return total; }

    public BigDecimal getChange() { return change; }

    public String getVoidReason() { return voidReason; }

    public SaleStatus getStatus() { return status; }
}
