package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;

/**
 * Why cash goes into or out of a drawer other than by selling, such as "To the safe" or "Milk for the tea". The manager ties it to a ledger account and
 * may cap one amount; the cashier only picks it.
 */
@Entity
@Table(name = "cash_reasons", schema = "pos")
public class CashReason extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "direction", nullable = false, length = 20)
    private CashDirection direction;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    /** The most at one time; null: any amount. */
    @Column(name = "\"limit\"", precision = 19, scale = 4)
    private BigDecimal limit;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected CashReason() { }

    public static CashReason create(String code, String name, CashDirection direction, String accountCode, BigDecimal limit) {
        if (!PosErrors.codeFits(code) || unfit(name, 100) || unfit(accountCode, 20)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (limit != null && (limit.signum() == 0 || !PosErrors.isMoney(limit))) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        var reason = new CashReason();
        reason.code = code(code);
        reason.name = name.trim();
        reason.direction = direction;
        reason.accountCode = accountCode.trim();
        reason.limit = limit;
        reason.isActive = true;
        return reason;
    }

    public void setActive(boolean active) { isActive = active; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public CashDirection getDirection() { return direction; }

    public String getAccountCode() { return accountCode; }

    public BigDecimal getLimit() { return limit; }

    public boolean isActive() { return isActive; }
}
