package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.util.UUID;

/**
 * One company, branches under it, departments under the company, a branch or another department. The code never changes;
 * switch a unit off instead of deleting it.
 */
@Entity
@Table(name = "org_units", schema = "iam")
public class OrgUnit extends AuditableEntity {

    public enum Kind { Company, Branch, Department }

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private Kind kind;

    @Column(name = "parent_id")
    private UUID parentId;

    @Column(name = "is_active", nullable = false)
    private boolean isActive;

    protected OrgUnit() { }

    public static OrgUnit create(String code, String name, Kind kind, OrgUnit parent) {
        if (kind == null || !Texts.code(code, 2, 20, "_-") || !Texts.required(name, 100)) {
            throw IdentityErrors.orgUnitInvalid("Code 2 to 20 characters (letters, digits, _ -); name 1 to 100.").toException();
        }
        var fits = switch (kind) {
            case Company -> parent == null;
            case Branch -> parent != null && parent.kind == Kind.Company;
            case Department -> parent != null;
        };
        if (!fits) {
            throw IdentityErrors.orgUnitInvalid(
                "A company has no parent; a branch sits under the company; a department under the company, a branch or a department.").toException();
        }
        if (parent != null && !parent.isActive) {
            throw IdentityErrors.orgUnitInvalid("Parent '" + parent.code + "' is switched off.").toException();
        }
        var unit = new OrgUnit();
        unit.code = code.trim().toUpperCase();
        unit.name = name.trim();
        unit.kind = kind;
        unit.parentId = parent == null ? null : parent.getId();
        unit.isActive = true;
        return unit;
    }

    public void rename(String newName) {
        if (!Texts.required(newName, 100)) {
            throw IdentityErrors.orgUnitInvalid("Name 1 to 100 characters.").toException();
        }
        name = newName.trim();
    }

    public void setActive(boolean active) { isActive = active; }

    public String getCode() { return code; }
    public String getName() { return name; }
    public Kind getKind() { return kind; }
    public UUID getParentId() { return parentId; }
    public boolean isActive() { return isActive; }
}
