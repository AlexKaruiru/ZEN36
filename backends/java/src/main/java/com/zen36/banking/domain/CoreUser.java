package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.List;

/** Our copy of a staff member's user in the core banking system, as last applied there. */
@Entity
@Table(name = "core_users", schema = "bnk")
public class CoreUser extends AuditableEntity {

    @Column(name = "staff_code", nullable = false, length = 30)
    private String staffCode;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "core_user_id", nullable = false, length = 50)
    private String coreUserId;

    @Column(name = "core_branch_code", nullable = false, length = 20)
    private String coreBranchCode;

    @Column(name = "roles", nullable = false, length = 700)
    private String roles;

    @Convert(converter = CoreUserStatus.Column.class)
    @Column(name = "status", nullable = false)
    private CoreUserStatus status = CoreUserStatus.Active;

    @Column(name = "disabled_at")
    private OffsetDateTime disabledAt;

    protected CoreUser() { }

    /** A user that already exists in core banking (first load) or was just created there. */
    public CoreUser(String staffCode, String name, String coreUserId, String coreBranch, List<String> roles) {
        this.staffCode = BnkErrors.codeOf(staffCode, 30, "Staff code");
        this.coreUserId = BnkErrors.codeOf(coreUserId, 50, "Core user id");
        coreBranchCode = BnkErrors.codeOf(coreBranch, 20, "Core branch");
        this.roles = BnkErrors.roles(roles);
        if (unfit(name, 200)) {
            throw BnkErrors.invalid("Name (up to 200) is required.").toException();
        }
        this.name = name.trim();
    }

    /** What core banking did for the request. */
    public void applied(AccessRequest request, OffsetDateTime at) {
        if (request.getKind() == AccessKind.Disable) {
            status = CoreUserStatus.Disabled;
            disabledAt = at;
            return;
        }
        status = CoreUserStatus.Active;
        disabledAt = null;
        coreBranchCode = request.getCoreBranchCode();
        roles = request.getRoles();
    }

    public String getStaffCode() { return staffCode; }

    public String getName() { return name; }

    public String getCoreUserId() { return coreUserId; }

    public String getCoreBranchCode() { return coreBranchCode; }

    public String getRoles() { return roles; }

    public CoreUserStatus getStatus() { return status; }

    public OffsetDateTime getDisabledAt() { return disabledAt; }
}
