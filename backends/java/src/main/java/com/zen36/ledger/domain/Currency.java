package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;

/** An ISO 4217 currency; exactly one is the base currency the books are kept in, chosen once. Same rules as in .NET. */
@Entity
@Table(name = "currencies", schema = "ledger")
public class Currency extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 3)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "decimal_places", nullable = false)
    private int decimalPlaces;

    @Column(name = "is_base", nullable = false)
    private boolean isBase;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected Currency() { }

    public static Currency create(String code, String name, int decimalPlaces, boolean isBase) {
        var normalized = Rules.code(code);
        if (!normalized.matches("[A-Z]{3}")) {
            throw LedgerErrors.CURRENCY_CODE_INVALID.toException();
        }
        if (Rules.blank(name)) {
            throw LedgerErrors.CURRENCY_NAME_REQUIRED.toException();
        }
        if (decimalPlaces < 0 || decimalPlaces > 4) {
            throw LedgerErrors.CURRENCY_DECIMALS_INVALID.toException();
        }
        var currency = new Currency();
        currency.code = normalized;
        currency.name = name.trim();
        currency.decimalPlaces = decimalPlaces;
        currency.isBase = isBase;
        currency.isActive = true;
        return currency;
    }

    public void deactivate() {
        if (isBase) {
            throw LedgerErrors.baseCurrencyCannotDeactivate(code).toException();
        }
        if (!isActive) {
            throw LedgerErrors.currencyAlreadyInState(code, false).toException();
        }
        isActive = false;
    }

    public void activate() {
        if (isActive) {
            throw LedgerErrors.currencyAlreadyInState(code, true).toException();
        }
        isActive = true;
    }

    /** Rounds to this currency's minor units, half away from zero. */
    public BigDecimal round(BigDecimal amount) { return amount.setScale(decimalPlaces, RoundingMode.HALF_UP); }

    public String getCode() { return code; }
    public String getName() { return name; }
    public int getDecimalPlaces() { return decimalPlaces; }
    public boolean isBase() { return isBase; }
    public boolean isActive() { return isActive; }
}
