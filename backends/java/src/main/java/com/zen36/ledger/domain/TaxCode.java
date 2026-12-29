package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import org.hibernate.annotations.SQLRestriction;

/** A tax code such as VAT16. Rate and accounts never change: a new rate is a new code. Maker-checker ("fin.tax_code"). */
@Entity
@Table(name = "tax_codes", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class TaxCode extends ApprovableEntity {

    public static final String RECORD_TYPE = "fin.tax_code";
    private static final BigDecimal HUNDRED = BigDecimal.valueOf(100);

    public record Breakdown(BigDecimal net, BigDecimal tax, BigDecimal gross) { }

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "rate", nullable = false, precision = 7, scale = 4)
    private BigDecimal rate;

    @Column(name = "output_account_code", length = 20)
    private String outputAccountCode;

    @Column(name = "input_account_code", length = 20)
    private String inputAccountCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected TaxCode() { }

    public static TaxCode create(String code, String name, BigDecimal rate, String outputAccountCode, String inputAccountCode) {
        var normalized = Rules.code(code);
        if (normalized.isEmpty() || normalized.length() > 20) {
            throw LedgerErrors.TAX_CODE_INVALID.toException();
        }
        if (rate.signum() < 0 || rate.compareTo(HUNDRED) > 0 || !Rules.fits(rate, 4)) {
            throw LedgerErrors.TAX_RATE_INVALID.toException();
        }
        var tax = new TaxCode();
        tax.outputAccountCode = Rules.clean(outputAccountCode);
        tax.inputAccountCode = Rules.clean(inputAccountCode);
        if (rate.signum() > 0 && (tax.outputAccountCode == null || tax.inputAccountCode == null)) {
            throw LedgerErrors.TAX_ACCOUNTS_REQUIRED.toException();
        }
        if (Rules.blank(name)) {
            throw LedgerErrors.TAX_NAME_REQUIRED.toException();
        }
        tax.code = normalized;
        tax.name = name.trim();
        tax.rate = rate;
        tax.isActive = true;
        return tax;
    }

    /** The only edit allowed; it needs approval again. */
    public void rename(String newName) {
        if (Rules.blank(newName)) {
            throw LedgerErrors.TAX_NAME_REQUIRED.toException();
        }
        name = newName.trim();
        markEdited();
    }

    public void deactivate() {
        if (!isActive) {
            throw LedgerErrors.taxCodeAlreadyInState(code, false).toException();
        }
        isActive = false;
    }

    public void activate() {
        if (isActive) {
            throw LedgerErrors.taxCodeAlreadyInState(code, true).toException();
        }
        isActive = true;
    }

    /** Exclusive: the amount is net, tax is added. Inclusive: it is gross, tax is taken out. Net + tax = gross exactly. */
    public Breakdown calculate(BigDecimal amount, boolean inclusive, int decimals) {
        if (isApproved() && !isActive) {
            throw LedgerErrors.taxCodeInactive(code).toException();
        }
        return calculateEvenIfInactive(amount, inclusive, decimals);
    }

    /** For what is taken back: its tax code may no longer be in use for new documents. */
    public Breakdown calculateEvenIfInactive(BigDecimal amount, boolean inclusive, int decimals) {
        if (!isApproved()) {
            throw LedgerErrors.taxCodeNotApproved(code, getStatus()).toException();
        }
        if (amount == null || amount.signum() < 0 || !Rules.fits(amount, decimals)) {
            throw LedgerErrors.TAX_AMOUNT_INVALID.toException();
        }
        var tax = amount.multiply(rate).divide(inclusive ? HUNDRED.add(rate) : HUNDRED, decimals, RoundingMode.HALF_UP);
        return inclusive ? new Breakdown(amount.subtract(tax), tax, amount) : new Breakdown(amount, tax, amount.add(tax));
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public BigDecimal getRate() { return rate; }
    public String getOutputAccountCode() { return outputAccountCode; }
    public String getInputAccountCode() { return inputAccountCode; }
    public boolean isActive() { return isActive; }
}
