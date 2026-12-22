package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.util.LinkedHashMap;
import java.util.Map;

@Entity
@Table(name = "accounts", schema = "ledger")
public class Account extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "type", nullable = false, length = 20)
    private AccountType type;

    @Column(name = "is_active", nullable = false)
    private boolean active;

    protected Account() { }

    public static Account create(String code, String name, AccountType type) {
        if (code == null || code.isBlank()) {
            throw LedgerErrors.ACCOUNT_CODE_REQUIRED.toException();
        }
        if (name == null || name.isBlank()) {
            throw LedgerErrors.ACCOUNT_NAME_REQUIRED.toException();
        }
        var account = new Account();
        account.code = code.trim();
        account.name = name.trim();
        account.type = type;
        account.active = true;
        return account;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public AccountType getType() { return type; }

    public boolean isActive() { return active; }

    public Map<String, Object> auditValues() {
        var v = new LinkedHashMap<String, Object>();
        v.put("Id", id);
        v.put("Code", code);
        v.put("Name", name);
        v.put("Type", type.ordinal());
        v.put("IsActive", active);
        return v;
    }
}
