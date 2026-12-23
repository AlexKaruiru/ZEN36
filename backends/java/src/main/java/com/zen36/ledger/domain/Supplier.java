package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A supplier; bills and payments are in its currency and post to its payable account. Code, currency and account never change. */
@Entity
@Table(name = "suppliers", schema = "ledger")
public class Supplier extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "payable_account_code", nullable = false, length = 20)
    private String payableAccountCode;

    @Column(name = "payment_terms_days", nullable = false)
    private int paymentTermsDays;

    @Column(name = "tax_number", length = 30)
    private String taxNumber;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected Supplier() { }

    public static Supplier create(String code, String name, String currencyCode, String payableAccountCode, int paymentTermsDays, String taxNumber) {
        var supplier = new Supplier();
        supplier.code = Rules.code(code);
        if (supplier.code.isEmpty() || supplier.code.length() > 20) {
            throw LedgerErrors.SUPPLIER_CODE_INVALID.toException();
        }
        if (Rules.blank(payableAccountCode) || Rules.blank(currencyCode)) {
            throw LedgerErrors.SUPPLIER_SETUP_INVALID.toException();
        }
        supplier.currencyCode = Rules.code(currencyCode);
        supplier.payableAccountCode = payableAccountCode.trim();
        supplier.isActive = true;
        supplier.update(name, paymentTermsDays, taxNumber);
        return supplier;
    }

    public void update(String newName, int termsDays, String newTaxNumber) {
        if (Rules.blank(newName)) {
            throw LedgerErrors.SUPPLIER_NAME_REQUIRED.toException();
        }
        if (termsDays < 0 || termsDays > 365) {
            throw LedgerErrors.SUPPLIER_SETUP_INVALID.toException();
        }
        name = newName.trim();
        paymentTermsDays = termsDays;
        taxNumber = Rules.clean(newTaxNumber);
    }

    public void deactivate() {
        if (!isActive) {
            throw LedgerErrors.supplierAlreadyInState(code, false).toException();
        }
        isActive = false;
    }

    public void activate() {
        if (isActive) {
            throw LedgerErrors.supplierAlreadyInState(code, true).toException();
        }
        isActive = true;
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public String getCurrencyCode() { return currencyCode; }
    public String getPayableAccountCode() { return payableAccountCode; }
    public int getPaymentTermsDays() { return paymentTermsDays; }
    public String getTaxNumber() { return taxNumber; }
    public boolean isActive() { return isActive; }
}
