package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A cash register: sells from one warehouse, keeps its cash in one ledger account. */
@Entity
@Table(name = "tills", schema = "pos")
public class Till extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "warehouse_code", nullable = false, length = 20)
    private String warehouseCode;

    @Column(name = "cash_account_code", nullable = false, length = 20)
    private String cashAccountCode;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected Till() { }

    public static Till create(String code, String name, String warehouseCode, String cashAccountCode) {
        if (!PosErrors.codeFits(code) || unfit(name, 100) || !PosErrors.codeFits(warehouseCode) || !PosErrors.codeFits(cashAccountCode)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        var till = new Till();
        till.code = code(code);
        till.name = name.trim();
        till.warehouseCode = code(warehouseCode);
        till.cashAccountCode = cashAccountCode.trim();
        till.isActive = true;
        return till;
    }

    public void setActive(boolean active) { isActive = active; }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getCashAccountCode() { return cashAccountCode; }

    public boolean isActive() { return isActive; }
}
