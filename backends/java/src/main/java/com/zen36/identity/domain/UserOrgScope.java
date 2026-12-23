package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.util.UUID;

/** A unit a user may see. No rows = every unit; a unit includes everything under it. */
@Entity
@Table(name = "user_org_scopes", schema = "iam")
public class UserOrgScope {

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @Column(name = "user_id", nullable = false)
    private UUID userId;

    @Column(name = "org_unit_id", nullable = false)
    private UUID orgUnitId;

    protected UserOrgScope() { }

    public UserOrgScope(UUID userId, UUID orgUnitId) {
        this.userId = userId;
        this.orgUnitId = orgUnitId;
    }

    public UUID getOrgUnitId() { return orgUnitId; }
}
