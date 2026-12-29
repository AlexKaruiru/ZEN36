package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;

/** Who pays a visit: cash (the patient), an insurer, a government scheme (SHA) or a corporate. Those other than cash are billed through their own customer in receivables. */
@Entity
@Table(name = "payers", schema = "hms")
public class Payer extends AuditableEntity {

    static final BigDecimal HUNDRED = BigDecimal.valueOf(100);

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Convert(converter = PayerKind.Column.class)
    @Column(name = "kind", nullable = false)
    private PayerKind kind;

    /** Share the patient pays of what the payer covers (0-100). */
    @Column(name = "co_pay_percent", nullable = false, precision = 5, scale = 2)
    private BigDecimal coPayPercent = BigDecimal.ZERO;

    /** Bills to this payer need a pre-authorisation number on the visit. */
    @Column(name = "requires_pre_auth", nullable = false)
    private boolean requiresPreAuth;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected Payer() { }

    public Payer(String code, String name, PayerKind kind, BigDecimal coPayPercent, boolean requiresPreAuth) {
        var wanted = code(code);
        if (HmsErrors.unfitCode(wanted, 20) || kind == null || unfit(name, 200, kind, coPayPercent, requiresPreAuth)) {
            throw HmsErrors.invalid("Payer: code, name, kind and a co-pay 0-100% (cash: no co-pay or pre-authorisation).").toException();
        }
        this.code = wanted;
        this.kind = kind;
        set(name, coPayPercent, requiresPreAuth);
    }

    private static boolean unfit(String name, int max, PayerKind kind, BigDecimal coPay, boolean preAuth) {
        return Checks.unfit(name, max) || HmsErrors.unfitMoney(coPay) || coPay.compareTo(HUNDRED) > 0 || kind == PayerKind.Cash && (coPay.signum() != 0 || preAuth);
    }

    private void set(String newName, BigDecimal coPay, boolean preAuth) {
        name = newName.strip();
        coPayPercent = coPay;
        requiresPreAuth = preAuth;
    }

    /** Bills already raised keep the share they were charged with. */
    public void change(String newName, BigDecimal coPay, boolean preAuth, boolean active) {
        if (unfit(newName, 200, kind, coPay, preAuth) || isCash() && !active) {
            throw HmsErrors.invalid("Payer: a name and a co-pay 0-100% (cash: no co-pay or pre-authorisation, and always in use).").toException();
        }
        set(newName, coPay, preAuth);
        isActive = active;
    }

    public boolean isCash() { return kind == PayerKind.Cash; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public PayerKind getKind() { return kind; }

    public BigDecimal getCoPayPercent() { return coPayPercent; }

    public boolean isRequiresPreAuth() { return requiresPreAuth; }

    public boolean isActive() { return isActive; }
}
