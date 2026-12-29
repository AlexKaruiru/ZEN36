package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A core banking GL account and the ERP ledger account its totals post to (many core accounts may share one). */
@Entity
@Table(name = "gl_maps", schema = "bnk")
public class GlMap extends AuditableEntity {

    @Column(name = "core_account", nullable = false, length = 40)
    private String coreAccount;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    protected GlMap() { }

    public GlMap(String coreAccount, String accountCode) {
        this.coreAccount = BnkErrors.codeOf(coreAccount, 40, "Core account");
        change(accountCode);
    }

    public final void change(String ledgerAccount) {
        if (unfit(ledgerAccount, 20)) {
            throw BnkErrors.invalid("Ledger account code (up to 20) is required.").toException();
        }
        accountCode = ledgerAccount.trim();
    }

    public String getCoreAccount() { return coreAccount; }

    public String getAccountCode() { return accountCode; }
}
