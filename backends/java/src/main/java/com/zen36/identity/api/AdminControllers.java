package com.zen36.identity.api;

import com.zen36.identity.application.IdentityDtos.*;
import com.zen36.identity.application.ConnectedAppService;
import com.zen36.identity.application.ImportHookService;
import com.zen36.identity.application.OrganisationService;
import com.zen36.identity.application.UserAdminService;
import com.zen36.identity.domain.ImportDelivery;
import com.zen36.infrastructure.security.AllowAnonymous;
import com.zen36.infrastructure.security.RequirePermission;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

/** Same routes, status codes and permissions as IdentityControllers and OrganisationControllers in .NET. */
public final class AdminControllers {

    private AdminControllers() { }

    private static String remarks(ApprovalDecisionRequest request) { return request == null ? null : request.remarks(); }

    @RestController
    @RequestMapping("/api/v1/iam")
    public static class Setup {

        private final UserAdminService admin;

        public Setup(UserAdminService admin) { this.admin = admin; }

        /** First administrator, once (no users yet, zen36.iam.bootstrap-token must match). */
        @AllowAnonymous
        @PostMapping("/bootstrap")
        @ResponseStatus(HttpStatus.CREATED)
        public UserDto bootstrap(@RequestBody BootstrapRequest request) { return admin.bootstrap(request); }

        @GetMapping("/permissions")
        @RequirePermission("core.roles.view")
        public List<PermissionDto> permissions() { return admin.permissions(); }

        @GetMapping("/security-events")
        @RequirePermission("core.security.view")
        public List<SecurityEventDto> securityEvents(@RequestParam(required = false) UUID userId, @RequestParam(required = false) OffsetDateTime from,
                                                     @RequestParam(required = false) OffsetDateTime to, @RequestParam(required = false) Integer take) {
            return admin.securityEvents(userId, from, to, take);
        }
    }

    @RestController
    @RequestMapping("/api/v1/iam/users")
    public static class Users {

        private final UserAdminService admin;

        public Users(UserAdminService admin) { this.admin = admin; }

        @GetMapping
        @RequirePermission("core.users.view")
        public List<UserDto> list() { return admin.listUsers(); }

        @GetMapping("/{id}")
        @RequirePermission("core.users.view")
        public UserDto get(@PathVariable UUID id) { return admin.getUser(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.users.manage")
        public UserDto create(@RequestBody CreateUserRequest request) { return admin.createUser(request); }

        @PostMapping("/{id}/roles")
        @RequirePermission("core.users.manage")
        public UserDto roles(@PathVariable UUID id, @RequestBody SetRolesRequest request) { return admin.setUserRoles(id, request.roleCodes()); }

        @PostMapping("/{id}/approve")
        @RequirePermission("core.users.approve")
        public UserDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return admin.approveUser(id, remarks(request)); }

        @PostMapping("/{id}/reject")
        @RequirePermission("core.users.approve")
        public UserDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return admin.rejectUser(id, remarks(request)); }

        @PostMapping("/{id}/lock")
        @RequirePermission("core.users.manage")
        public UserDto lock(@PathVariable UUID id, @RequestBody ReasonRequest request) { return admin.lockUser(id, request.reason()); }

        @PostMapping("/{id}/unlock")
        @RequirePermission("core.users.manage")
        public UserDto unlock(@PathVariable UUID id) { return admin.unlockUser(id); }

        @PostMapping("/{id}/disable")
        @RequirePermission("core.users.manage")
        public UserDto disable(@PathVariable UUID id) { return admin.setUserDisabled(id, true); }

        @PostMapping("/{id}/enable")
        @RequirePermission("core.users.manage")
        public UserDto enable(@PathVariable UUID id) { return admin.setUserDisabled(id, false); }

        @PostMapping("/{id}/reset-password")
        @RequirePermission("core.users.manage")
        public UserDto resetPassword(@PathVariable UUID id, @RequestBody ResetPasswordRequest request) { return admin.resetPassword(id, request.temporaryPassword()); }

        @PostMapping("/{id}/revoke-sessions")
        @RequirePermission("core.users.manage")
        public UserDto revokeSessions(@PathVariable UUID id) { return admin.revokeSessions(id); }

        /** Super users and service accounts. Needs the approve right; never on yourself. */
        @PostMapping("/{id}/password-never-expires")
        @RequirePermission("core.users.approve")
        public UserDto passwordNeverExpires(@PathVariable UUID id, @RequestBody PasswordNeverExpiresRequest request) {
            return admin.setPasswordNeverExpires(id, Boolean.TRUE.equals(request.neverExpires()));
        }
    }

    @RestController
    @RequestMapping("/api/v1/iam/roles")
    public static class Roles {

        private final UserAdminService admin;

        public Roles(UserAdminService admin) { this.admin = admin; }

        @GetMapping
        @RequirePermission("core.roles.view")
        public List<RoleDto> list() { return admin.listRoles(); }

        @GetMapping("/{id}")
        @RequirePermission("core.roles.view")
        public RoleDto get(@PathVariable UUID id) { return admin.getRole(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.roles.manage")
        public RoleDto create(@RequestBody CreateRoleRequest request) { return admin.createRole(request); }

        @PostMapping("/{id}/permissions")
        @RequirePermission("core.roles.manage")
        public RoleDto setPermissions(@PathVariable UUID id, @RequestBody SetPermissionsRequest request) { return admin.setRolePermissions(id, request.permissions()); }

        @PostMapping("/{id}/approve")
        @RequirePermission("core.roles.approve")
        public RoleDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return admin.approveRole(id, remarks(request)); }

        @PostMapping("/{id}/reject")
        @RequirePermission("core.roles.approve")
        public RoleDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return admin.rejectRole(id, remarks(request)); }
    }

    /** Outside systems that call this API with a key of their own (header X-Api-Key). */
    @RestController
    @RequestMapping("/api/v1/iam/apps")
    public static class Apps {

        private final ConnectedAppService apps;

        public Apps(ConnectedAppService apps) { this.apps = apps; }

        @GetMapping
        @RequirePermission("core.apps.view")
        public List<ConnectedAppDto> list() { return apps.list(); }

        @GetMapping("/{id}")
        @RequirePermission("core.apps.view")
        public ConnectedAppDto get(@PathVariable UUID id) { return apps.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.apps.manage")
        public ConnectedAppDto create(@RequestBody CreateConnectedAppRequest request) { return apps.create(request); }

        @PutMapping("/{id}")
        @RequirePermission("core.apps.manage")
        public ConnectedAppDto change(@PathVariable UUID id, @RequestBody ChangeConnectedAppRequest request) { return apps.change(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("core.apps.approve")
        public ConnectedAppDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return apps.approve(id, remarks(request)); }

        @PostMapping("/{id}/reject")
        @RequirePermission("core.apps.approve")
        public ConnectedAppDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return apps.reject(id, remarks(request)); }

        @PostMapping("/{id}/active")
        @RequirePermission("core.apps.manage")
        public ConnectedAppDto setActive(@PathVariable UUID id, @RequestBody SetConnectedAppActiveRequest request) { return apps.setActive(id, request.isActive()); }

        @PostMapping("/{id}/keys")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.apps.manage")
        public NewAppKeyDto createKey(@PathVariable UUID id, @RequestBody CreateAppKeyRequest request) { return apps.createKey(id, request.validDays()); }

        @PostMapping("/{id}/keys/{keyId}/revoke")
        @RequirePermission("core.apps.manage")
        public ConnectedAppDto revokeKey(@PathVariable UUID id, @PathVariable UUID keyId) { return apps.revokeKey(id, keyId); }
    }

    /** Webhooks of a connected app: which list, which fields, what came in. */
    @RestController
    @RequestMapping("/api/v1/iam/apps/{id}/hooks")
    public static class ImportHooks {

        private final ImportHookService hooks;

        public ImportHooks(ImportHookService hooks) { this.hooks = hooks; }

        @GetMapping
        @RequirePermission("core.apps.view")
        public List<ImportHookDto> list(@PathVariable UUID id) { return hooks.list(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.apps.manage")
        public ImportHookDto create(@PathVariable UUID id, @RequestBody SaveImportHookRequest request) { return hooks.create(id, request); }

        @PutMapping("/{hookId}")
        @RequirePermission("core.apps.manage")
        public ImportHookDto change(@PathVariable UUID id, @PathVariable UUID hookId, @RequestBody SaveImportHookRequest request) { return hooks.change(id, hookId, request); }

        @PostMapping("/try")
        @RequirePermission("core.apps.manage")
        public ImportHookTrialDto tryOut(@PathVariable UUID id, @RequestBody TryImportHookRequest request) { return hooks.tryOut(id, request); }

        @GetMapping("/{hookId}/deliveries")
        @RequirePermission("core.apps.view")
        public List<ImportDeliveryDto> deliveries(@PathVariable UUID id, @PathVariable UUID hookId, @RequestParam(required = false) ImportDelivery.Status status) {
            return hooks.deliveries(id, hookId, status);
        }

        @GetMapping("/{hookId}/deliveries/{deliveryId}")
        @RequirePermission("core.apps.view")
        public ImportDeliveryDetailDto delivery(@PathVariable UUID id, @PathVariable UUID hookId, @PathVariable UUID deliveryId) { return hooks.delivery(id, hookId, deliveryId); }

        @PostMapping("/{hookId}/deliveries/{deliveryId}/retry")
        @RequirePermission("core.apps.manage")
        public ImportDeliveryDto retry(@PathVariable UUID id, @PathVariable UUID hookId, @PathVariable UUID deliveryId) { return hooks.retry(id, hookId, deliveryId); }

        @PostMapping("/{hookId}/deliveries/{deliveryId}/dismiss")
        @RequirePermission("core.apps.manage")
        public ImportDeliveryDto dismiss(@PathVariable UUID id, @PathVariable UUID hookId, @PathVariable UUID deliveryId) { return hooks.dismiss(id, hookId, deliveryId); }
    }

    /** Where other systems send their records. */
    @RestController
    @RequestMapping("/api/v1")
    public static class Hooks {

        private final ImportHookService hooks;

        public Hooks(ImportHookService hooks) { this.hooks = hooks; }

        @GetMapping("/iam/import-targets")
        @RequirePermission("core.apps.view")
        public List<ImportTargetDto> targets() { return hooks.targets(); }

        /** Only for the app the webhook belongs to; the service checks it, and the permission of the list. The body as it was sent: its hash tells whether it came before. */
        @PostMapping("/hooks/{hookId}")
        public ImportDeliveryDto receive(@PathVariable UUID hookId, @RequestBody byte[] body, @RequestHeader(name = "Idempotency-Key", required = false) String idempotencyKey) {
            return hooks.receive(hookId, new String(body, java.nio.charset.StandardCharsets.UTF_8), idempotencyKey);
        }
    }

    @RestController
    @RequestMapping("/api/v1/iam/org-units")
    public static class OrgUnits {

        private final OrganisationService organisation;

        public OrgUnits(OrganisationService organisation) { this.organisation = organisation; }

        @GetMapping
        @RequirePermission("core.org.view")
        public List<OrgUnitDto> list() { return organisation.list(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("core.org.manage")
        public OrgUnitDto create(@RequestBody CreateOrgUnitRequest request) { return organisation.create(request); }

        @PostMapping("/{id}/rename")
        @RequirePermission("core.org.manage")
        public OrgUnitDto rename(@PathVariable UUID id, @RequestBody RenameOrgUnitRequest request) { return organisation.rename(id, request.name()); }

        @PostMapping("/{id}/active")
        @RequirePermission("core.org.manage")
        public OrgUnitDto setActive(@PathVariable UUID id, @RequestBody SetOrgUnitActiveRequest request) {
            return organisation.setActive(id, Boolean.TRUE.equals(request.isActive()));
        }
    }

    /** Which units a user may see (branch scope). No units = every unit. Takes effect at the next sign-in or refresh. */
    @RestController
    @RequestMapping("/api/v1/iam/users/{id}/scope")
    public static class UserScope {

        private final OrganisationService organisation;

        public UserScope(OrganisationService organisation) { this.organisation = organisation; }

        @GetMapping
        @RequirePermission("core.users.view")
        public UserScopeDto get(@PathVariable UUID id) { return organisation.getUserScope(id); }

        @PostMapping
        @RequirePermission("core.users.approve")
        public UserScopeDto set(@PathVariable UUID id, @RequestBody SetUserScopeRequest request) { return organisation.setUserScope(id, request.unitCodes()); }
    }
}
