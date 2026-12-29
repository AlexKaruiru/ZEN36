package com.zen36.banking.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** An ERP branch (org unit code) and the core banking branch code it stands for. */
@Entity
@Table(name = "branch_maps", schema = "bnk")
public class BranchMap extends AuditableEntity {

    @Column(name = "org_unit_code", nullable = false, length = 30)
    private String orgUnitCode;

    @Column(name = "core_branch_code", nullable = false, length = 20)
    private String coreBranchCode;

    protected BranchMap() { }

    public BranchMap(String orgUnitCode, String coreBranchCode) {
        this.orgUnitCode = BnkErrors.codeOf(orgUnitCode, 30, "Org unit");
        change(coreBranchCode);
    }

    public final void change(String coreBranch) { coreBranchCode = BnkErrors.codeOf(coreBranch, 20, "Core branch"); }

    public String getOrgUnitCode() { return orgUnitCode; }

    public String getCoreBranchCode() { return coreBranchCode; }
}
