package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** How a customer pays. Cash lands in the till's cash account; every other method in its own (clearing) account. */
@Entity
@Table(name = "payment_methods", schema = "pos")
public class PaymentMethod extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private PaymentKind kind;

    @Column(name = "account_code", length = 20)
    private String accountCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected PaymentMethod() { }

    public static PaymentMethod create(String code, String name, PaymentKind kind, String accountCode) {
        var account = clean(accountCode);
        if (!PosErrors.codeFits(code) || unfit(name, 100) || longer(account, 20)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if ((kind == PaymentKind.Cash) != (account == null)) {
            throw PosErrors.CASH_ACCOUNT_RULE.toException();
        }
        var method = new PaymentMethod();
        method.code = code(code);
        method.name = name.trim();
        method.kind = kind;
        method.accountCode = account;
        method.isActive = true;
        return method;
    }

    public void setActive(boolean active) { isActive = active; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public PaymentKind getKind() { return kind; }

    public String getAccountCode() { return accountCode; }

    public boolean isActive() { return isActive; }
}
