package com.zen36.identity.application;

import com.zen36.identity.domain.ImportDelivery;
import com.zen36.identity.domain.ImportHook;
import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import tools.jackson.databind.JsonNode;
import com.zen36.identity.domain.OrgUnit;
import com.zen36.identity.domain.SecurityEvent;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** User, role and organisation shapes, field for field the same as IdentityDtos and OrganisationService in .NET. */
public final class IdentityDtos {

    private IdentityDtos() { }

    public record BootstrapRequest(String setupToken, String userName, String email, String displayName, String password) { }

    public record CreateUserRequest(String userName, String email, String displayName, List<String> roleCodes, String initialPassword) { }

    public record SetRolesRequest(List<String> roleCodes) { }

    public record ApprovalDecisionRequest(String remarks, OffsetDateTime changedAt) { }

    public record ReasonRequest(String reason) { }

    public record ResetPasswordRequest(String temporaryPassword) { }

    public record PasswordNeverExpiresRequest(Boolean neverExpires) { }

    public record UserDto(UUID id, String userName, String email, String displayName, boolean isDisabled, boolean isLocked, String lockReason,
                          boolean passwordNeverExpires, OffsetDateTime lastLoginAt, OffsetDateTime activatedAt, List<String> roles, List<String> proposedRoles,
                          ApprovalStatus status, String createdBy, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy) { }

    public record CreateRoleRequest(String code, String name, List<String> permissions) { }

    public record SetPermissionsRequest(List<String> permissions) { }

    public record RoleDto(UUID id, String code, String name, OffsetDateTime activatedAt, List<String> permissions, List<String> proposedPermissions,
                          ApprovalStatus status, String createdBy, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String changedBy) { }

    public record CreateConnectedAppRequest(String code, String name, String contact, String roleCode, int requestsPerMinute, List<String> allowedAddresses) { }

    public record ChangeConnectedAppRequest(String name, String contact, int requestsPerMinute, List<String> allowedAddresses) { }

    public record SetConnectedAppActiveRequest(boolean isActive) { }

    public record CreateAppKeyRequest(int validDays) { }

    public record AppKeyDto(UUID id, String prefix, String createdBy, OffsetDateTime createdAt, OffsetDateTime expiresAt, String revokedBy, OffsetDateTime revokedAt,
                            OffsetDateTime lastUsedAt, String lastAddress, boolean works) { }

    public record ConnectedAppDto(UUID id, String code, String name, String contact, String signsAs, String roleCode, String roleName, List<String> permissions,
                                  List<String> permissionsLeftOut, int requestsPerMinute, List<String> allowedAddresses, boolean isActive, List<AppKeyDto> keys,
                                  ApprovalStatus status, String createdBy, OffsetDateTime createdAt, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                                  String changedBy) { }

    public record ImportTargetDto(String code, String permission, List<ImportTarget.Field> fields) { }

    public record SaveImportHookRequest(String name, String target, String rowsAt, List<ImportHook.Field> fields, boolean isActive) { }

    public record TryImportHookRequest(String target, String rowsAt, List<ImportHook.Field> fields, String sample) { }

    public record ImportHookTrialDto(JsonNode rows, List<RowImport.Problem> problems) { }

    public record ImportHookDto(UUID id, String name, String target, String rowsAt, List<ImportHook.Field> fields, boolean isActive, String address, int refused,
                                String createdBy, OffsetDateTime createdAt) { }

    public record ImportDeliveryDto(UUID id, OffsetDateTime receivedAt, ImportDelivery.Status status, int rows, List<RowImport.Problem> problems, int tries,
                                    String handledBy, OffsetDateTime handledAt) {
        static ImportDeliveryDto of(ImportDelivery d) {
            return new ImportDeliveryDto(d.getId(), d.getReceivedAt(), d.getStatus(), d.getRows(), d.problems(), d.getTries(), d.getHandledBy(), d.getHandledAt());
        }
    }

    public record ImportDeliveryDetailDto(ImportDeliveryDto delivery, String body) { }

    public record NewAppKeyDto(String key, ConnectedAppDto app) { }

    public record PermissionDto(String module, String permission) { }

    public record SecurityEventDto(String kind, UUID userId, String userName, String actor, String ip, String detail, OffsetDateTime at) {
        static SecurityEventDto of(SecurityEvent e) {
            return new SecurityEventDto(e.getKind(), e.getUserId(), e.getUserName(), e.getActor(), e.getIp(), e.getDetail(), e.getAt());
        }
    }

    public record OrgUnitDto(UUID id, String code, String name, OrgUnit.Kind kind, String parentCode, boolean isActive, String createdBy, OffsetDateTime createdAt) { }

    public record CreateOrgUnitRequest(String code, String name, OrgUnit.Kind kind, String parentCode) { }

    public record RenameOrgUnitRequest(String name) { }

    public record SetOrgUnitActiveRequest(Boolean isActive) { }

    /** What papers print about the client. name: the company in the organisation; null when there is none yet. */
    public record CompanyDto(String name, String address, String phone, String email, String website, String taxPin, String logo, String paymentDetails, String colour) { }

    /** What anyone may see before signing in. */
    public record BrandDto(String name, String logo, String colour) { }

    /** Replaces everything; leave out what is not to be printed. logo: a PNG or JPEG as a data URL. */
    public record SetCompanyRequest(String address, String phone, String email, String website, String taxPin, String logo, String paymentDetails, String colour) { }

    public record SetUserScopeRequest(List<String> unitCodes) { }

    /** assigned: the units given to the user; effective: those plus everything under them, null = every unit. */
    public record UserScopeDto(UUID userId, String userName, List<String> assigned, List<String> effective) { }
}
