package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** Cash put into or taken out of the drawer during a shift. It changes what the drawer should hold, and is booked with the shift. */
@Entity
@Table(name = "cash_movements", schema = "pos")
public class CashMovement extends AuditableEntity {

    @Column(name = "shift_id", nullable = false)
    private UUID shiftId;

    /** The till's own id: sent twice, recorded once. */
    @Column(name = "client_reference", nullable = false, length = 100)
    private String clientReference;

    @Column(name = "reason_code", nullable = false, length = 20)
    private String reasonCode;

    @Column(name = "reason_name", nullable = false, length = 100)
    private String reasonName;

    @Enumerated(EnumType.STRING)
    @Column(name = "direction", nullable = false, length = 20)
    private CashDirection direction;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    /** Who got it, or the number of the slip. */
    @Column(name = "note", length = 200)
    private String note;

    /** Filled when it was a mistake; it then counts for nothing. */
    @Column(name = "void_reason", length = 500)
    private String voidReason;

    protected CashMovement() { }

    /** What the drawer should hold is not checked: a refusal would tell the cashier, who has to count blind. */
    public static CashMovement record(Shift shift, CashReason reason, String clientReference, BigDecimal amount, String note) {
        if (longer(clean(note), 200) || unfit(clientReference, 100)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (amount.signum() == 0 || !PosErrors.isMoney(amount)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        if (reason.getLimit() != null && amount.compareTo(reason.getLimit()) > 0) {
            throw PosErrors.cashOverLimit(reason.getName(), reason.getLimit()).toException();
        }
        shift.moveCash(reason.getDirection(), amount);
        var movement = new CashMovement();
        movement.shiftId = shift.getId();
        movement.clientReference = clientReference.trim();
        movement.reasonCode = reason.getCode();
        movement.reasonName = reason.getName();
        movement.direction = reason.getDirection();
        movement.accountCode = reason.getAccountCode();
        movement.amount = amount;
        movement.note = clean(note);
        return movement;
    }

    public void undo(Shift shift, String why) {
        if (isVoided()) {
            throw PosErrors.CASH_MOVEMENT_VOIDED.toException();
        }
        if (unfit(why, 500)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        shift.moveCash(direction, amount.negate());
        voidReason = why.trim();
    }

    public boolean isVoided() { return voidReason != null; }

    public UUID getShiftId() { return shiftId; }

    public String getReasonCode() { return reasonCode; }

    public String getReasonName() { return reasonName; }

    public CashDirection getDirection() { return direction; }

    public String getAccountCode() { return accountCode; }

    public BigDecimal getAmount() { return amount; }

    public String getNote() { return note; }

    public String getVoidReason() { return voidReason; }
}
