package com.zen36.inventory.domain;


import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;

/**
 * A stocked item, valued at weighted average cost per warehouse. The inventory account (Asset) carries its value; count differences go to the
 * adjustment account (Expense or Income). Accounts can change only while it has no stock.
 */
@Entity
@Table(name = "items", schema = "inv")
public class Item extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "unit", nullable = false, length = 20)
    private String unit;

    @Column(name = "inventory_account_code", nullable = false, length = 20)
    private String inventoryAccountCode;

    @Column(name = "adjustment_account_code", nullable = false, length = 20)
    private String adjustmentAccountCode;

    /** When what all warehouses hold falls to this or below, the item is on the reorder list. */
    @Column(name = "reorder_level", precision = 19, scale = 4)
    private BigDecimal reorderLevel;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected Item() { }

    public static Item create(String code, String name, String unit, String inventoryAccount, String adjustmentAccount, BigDecimal reorderLevel) {
        var item = new Item();
        item.code = Codes.checked(code);
        item.updateDetails(name, unit, reorderLevel, true);
        item.setAccounts(inventoryAccount, adjustmentAccount);
        return item;
    }

    public void updateDetails(String name, String unit, BigDecimal reorderLevel, boolean active) {
        if (unfit(name, 200)) {
            throw InvErrors.NAME_REQUIRED.toException();
        }
        if (unfit(unit, 20)) {
            throw InvErrors.UNIT_REQUIRED.toException();
        }
        if (reorderLevel != null && reorderLevel.signum() < 0) {
            throw InvErrors.REORDER_LEVEL_INVALID.toException();
        }
        this.name = name.trim();
        this.unit = unit.trim();
        this.reorderLevel = reorderLevel;
        isActive = active;
    }

    /** The service refuses this while the item has stock (its value sits in the old account). */
    public void setAccounts(String inventoryAccount, String adjustmentAccount) {
        if (unfit(inventoryAccount, 20) || unfit(adjustmentAccount, 20)) {
            throw InvErrors.ACCOUNTS_REQUIRED.toException();
        }
        inventoryAccountCode = inventoryAccount.trim();
        adjustmentAccountCode = adjustmentAccount.trim();
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getUnit() { return unit; }

    public String getInventoryAccountCode() { return inventoryAccountCode; }

    public String getAdjustmentAccountCode() { return adjustmentAccountCode; }

    public BigDecimal getReorderLevel() { return reorderLevel; }

    public boolean isActive() { return isActive; }
}
