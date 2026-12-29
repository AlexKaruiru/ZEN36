package com.zen36.inventory.domain;


import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;

/** A stores location. Stock is kept per item per warehouse. */
@Entity
@Table(name = "warehouses", schema = "inv")
public class Warehouse extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected Warehouse() { }

    public static Warehouse create(String code, String name) {
        var warehouse = new Warehouse();
        warehouse.code = Codes.checked(code);
        warehouse.update(name, true);
        return warehouse;
    }

    /** Deactivating is refused by the service while the warehouse holds stock. */
    public void update(String name, boolean active) {
        if (Checks.unfit(name, 200)) {
            throw InvErrors.NAME_REQUIRED.toException();
        }
        this.name = name.trim();
        isActive = active;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public boolean isActive() { return isActive; }
}
