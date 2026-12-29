package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;

/** A customer; invoices and receipts are in its currency and post to its receivable account. Code, currency and account never change. */
@Entity
@Table(name = "customers", schema = "ledger")
public class Customer extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "receivable_account_code", nullable = false, length = 20)
    private String receivableAccountCode;

    @Column(name = "payment_terms_days", nullable = false)
    private int paymentTermsDays;

    @Column(name = "credit_limit", precision = 19, scale = 4)
    private BigDecimal creditLimit;

    @Column(name = "tax_number", length = 30)
    private String taxNumber;

    /** Where papers are sent. */
    @Column(name = "email", length = 200)
    private String email;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected Customer() { }

    public static Customer create(String code, String name, String currencyCode, String receivableAccountCode, int paymentTermsDays, BigDecimal creditLimit,
                                  String taxNumber, String email) {
        var customer = new Customer();
        customer.code = Rules.code(code);
        if (customer.code.isEmpty() || customer.code.length() > 20) {
            throw LedgerErrors.CUSTOMER_CODE_INVALID.toException();
        }
        if (Rules.blank(receivableAccountCode) || Rules.blank(currencyCode)) {
            throw LedgerErrors.CUSTOMER_SETUP_INVALID.toException();
        }
        customer.currencyCode = Rules.code(currencyCode);
        customer.receivableAccountCode = receivableAccountCode.trim();
        customer.isActive = true;
        customer.update(name, paymentTermsDays, creditLimit, taxNumber, email);
        return customer;
    }

    /** creditLimit: most the customer may owe, in its currency; null = no limit. */
    public void update(String newName, int termsDays, BigDecimal limit, String newTaxNumber, String newEmail) {
        if (Rules.blank(newName)) {
            throw LedgerErrors.CUSTOMER_NAME_REQUIRED.toException();
        }
        if (termsDays < 0 || termsDays > 365 || (limit != null && limit.signum() < 0)) {
            throw LedgerErrors.CUSTOMER_SETUP_INVALID.toException();
        }
        name = newName.trim();
        paymentTermsDays = termsDays;
        creditLimit = limit;
        taxNumber = Rules.clean(newTaxNumber);
        email = Rules.clean(newEmail);
    }

    public void deactivate() {
        if (!isActive) {
            throw LedgerErrors.customerAlreadyInState(code, false).toException();
        }
        isActive = false;
    }

    public void activate() {
        if (isActive) {
            throw LedgerErrors.customerAlreadyInState(code, true).toException();
        }
        isActive = true;
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public String getCurrencyCode() { return currencyCode; }
    public String getReceivableAccountCode() { return receivableAccountCode; }
    public int getPaymentTermsDays() { return paymentTermsDays; }
    public BigDecimal getCreditLimit() { return creditLimit; }
    public String getTaxNumber() { return taxNumber; }
    public String getEmail() { return email; }
    public boolean isActive() { return isActive; }
}
