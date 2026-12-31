package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/**
 * A basket set aside while its customer fetches something, so that the next one can be served. Not a sale: no receipt number, no stock and no money. Any
 * till of the same warehouse can recall it, once. Kept for good, also when discarded: taking the cash and then discarding the basket is a known trick.
 */
@Entity
@Table(name = "held_sales", schema = "pos")
public class HeldSale extends AuditableEntity {

    private static final int MAX_LINES = 500;

    @Column(name = "shift_id", nullable = false)
    private UUID shiftId;

    @Column(name = "till_code", nullable = false, length = 20)
    private String tillCode;

    @Column(name = "warehouse_code", nullable = false, length = 20)
    private String warehouseCode;

    /** The till's own id of the basket: sent twice, held once. */
    @Column(name = "client_reference", nullable = false, length = 100)
    private String clientReference;

    /** What the cashier will know it by, such as "Red jacket". */
    @Column(name = "note", length = 100)
    private String note;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private HeldSaleStatus status = HeldSaleStatus.Held;

    /** The shift that recalled or discarded it. */
    @Column(name = "ended_shift_id")
    private UUID endedShiftId;

    @Column(name = "ended_at")
    private OffsetDateTime endedAt;

    @Column(name = "ended_by", length = 100)
    private String endedBy;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<HeldSaleLine> lines = new ArrayList<>();

    protected HeldSale() { }

    public static HeldSale create(Shift shift, String warehouseCode, String clientReference, String note, List<HeldSaleLine> lines) {
        if (unfit(clientReference, 100) || longer(clean(note), 100)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (lines.isEmpty() || lines.size() > MAX_LINES) {
            throw PosErrors.HELD_SALE_EMPTY.toException();
        }
        shift.checkOpen();
        var held = new HeldSale();
        held.shiftId = shift.getId();
        held.tillCode = shift.getTillCode();
        held.warehouseCode = warehouseCode;
        held.clientReference = clientReference.trim();
        held.note = clean(note);
        lines.forEach(l -> held.lines.add(l.of(held)));
        return held;
    }

    /** Recalled again by the same shift is fine: the answer to the first time may have been lost. */
    public void recall(Shift shift, String userName) {
        shift.checkOpen();
        if (status != HeldSaleStatus.Recalled || !shift.getId().equals(endedShiftId)) {
            end(HeldSaleStatus.Recalled, shift, userName);
        }
    }

    public void discard(Shift shift, String userName) {
        shift.checkOpen();
        end(HeldSaleStatus.Discarded, shift, userName);
    }

    private void end(HeldSaleStatus how, Shift shift, String userName) {
        if (status != HeldSaleStatus.Held) {
            throw PosErrors.HELD_SALE_GONE.toException();
        }
        status = how;
        endedShiftId = shift.getId();
        endedAt = OffsetDateTime.now(ZoneOffset.UTC);
        endedBy = userName;
    }

    public String getTillCode() { return tillCode; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getNote() { return note; }

    public HeldSaleStatus getStatus() { return status; }

    public List<HeldSaleLine> getLines() { return lines; }
}
