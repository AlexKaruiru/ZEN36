package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A bank or cash account, one-to-one with an Asset GL account; only the last 4 digits of the real number are kept. Base currency only for now. */
@Entity
@Table(name = "bank_accounts", schema = "ledger")
public class BankAccount extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "bank_name", length = 100)
    private String bankName;

    @Column(name = "account_number_last4", length = 4)
    private String accountNumberLast4;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "gl_account_code", nullable = false, length = 20)
    private String glAccountCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected BankAccount() { }

    public static BankAccount create(String code, String name, String bankName, String accountNumberLast4, String currencyCode, String glAccountCode) {
        var bank = new BankAccount();
        bank.code = Rules.code(code);
        if (bank.code.isEmpty() || bank.code.length() > 20) {
            throw LedgerErrors.BANK_CODE_INVALID.toException();
        }
        if (Rules.blank(glAccountCode) || Rules.blank(currencyCode)) {
            throw LedgerErrors.BANK_SETUP_INVALID.toException();
        }
        bank.currencyCode = Rules.code(currencyCode);
        bank.glAccountCode = glAccountCode.trim();
        bank.isActive = true;
        bank.update(name, bankName, accountNumberLast4);
        return bank;
    }

    public void update(String newName, String newBankName, String last4) {
        if (Rules.blank(newName)) {
            throw LedgerErrors.BANK_NAME_REQUIRED.toException();
        }
        var digits = Rules.clean(last4);
        if (digits != null && !digits.matches("[0-9]{4}")) {
            throw LedgerErrors.BANK_LAST4_INVALID.toException();
        }
        name = newName.trim();
        bankName = Rules.clean(newBankName);
        accountNumberLast4 = digits;
    }

    public void deactivate() {
        if (!isActive) {
            throw LedgerErrors.bankAlreadyInState(code, false).toException();
        }
        isActive = false;
    }

    public void activate() {
        if (isActive) {
            throw LedgerErrors.bankAlreadyInState(code, true).toException();
        }
        isActive = true;
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public String getBankName() { return bankName; }
    public String getAccountNumberLast4() { return accountNumberLast4; }
    public String getCurrencyCode() { return currencyCode; }
    public String getGlAccountCode() { return glAccountCode; }
    public boolean isActive() { return isActive; }
}
