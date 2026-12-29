package com.zen36.identity.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.identity.application.IdentityDtos.BootstrapRequest;
import com.zen36.identity.application.IdentityDtos.CreateRoleRequest;
import com.zen36.identity.application.IdentityDtos.CreateUserRequest;
import com.zen36.identity.application.IdentityDtos.PermissionDto;
import com.zen36.identity.application.IdentityDtos.RoleDto;
import com.zen36.identity.application.IdentityDtos.SecurityEventDto;
import com.zen36.identity.application.IdentityDtos.UserDto;
import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.Role;
import com.zen36.identity.domain.SecurityEvent;
import com.zen36.identity.domain.UserCredential;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Users and roles, same behaviour as UserAdminService in .NET. New users, role changes and permission changes are
 * maker-checker; lock, unlock, disable, password reset and ending sessions take effect at once and are security events.
 */
@Service
@Transactional
public class UserAdminService {

    private static final String BOOTSTRAP = "system:bootstrap";

    private final Store store;
    private final AuthService auth;
    private final ModuleRegistry registry;
    private final ApprovalPolicy approvals;
    private final Live<IamOptions> options;

    public UserAdminService(Store store, AuthService auth, ModuleRegistry registry, ApprovalPolicy approvals, Live<IamOptions> options) {
        this.store = store;
        this.auth = auth;
        this.registry = registry;
        this.approvals = approvals;
        this.options = options;
    }

    /** First administrator, once: no users yet and the right zen36.iam.bootstrap-token. Creates role ADMIN ("*"). */
    public UserDto bootstrap(BootstrapRequest r) {
        var expected = options.get().bootstrapToken();
        if (expected.isEmpty() || r.setupToken() == null
            || !MessageDigest.isEqual(r.setupToken().getBytes(StandardCharsets.UTF_8), expected.getBytes(StandardCharsets.UTF_8))
            || store.first(AppUser.class, "select u from AppUser u") != null) {
            throw IdentityErrors.BOOTSTRAP_CLOSED.toException();
        }
        return CurrentUser.runAs(BOOTSTRAP, () -> {
            var role = Role.create("ADMIN", "Administrator", List.of(Role.ALL_PERMISSIONS));
            role.autoApprove(BOOTSTRAP, "First administrator role (set-up)");
            role.applyIfApproved(store::flush);
            store.add(role);
            var user = AppUser.create(r.userName(), r.email(), r.displayName(), List.of(role.getId()));
            user.autoApprove(BOOTSTRAP, "First administrator (set-up)");
            user.applyIfApproved(store::flush);
            store.add(user);
            auth.addCredential(user, r.password(), false);
            event(SecurityEvent.Kind.Bootstrap, user, null);
            store.flushOr(IdentityErrors.BOOTSTRAP_CLOSED); // a parallel set-up won
            return dto(user, null, Map.of(role.getId(), role.getCode()));
        });
    }

    public List<UserDto> listUsers() {
        var users = store.top(AppUser.class, 2000, "select u from AppUser u order by u.userName");
        var credentials = store.list(UserCredential.class, "select c from UserCredential c where c.id in ?1", users.stream().map(AppUser::getId).toList())
            .stream().collect(Collectors.toMap(UserCredential::getId, Function.identity()));
        var codes = roleCodes();
        return users.stream().map(u -> dto(u, credentials.get(u.getId()), codes)).toList();
    }

    public UserDto getUser(UUID id) {
        var user = store.find(AppUser.class, id);
        if (user == null) {
            throw IdentityErrors.userNotFound(id).toException();
        }
        return dto(user);
    }

    public UserDto createUser(CreateUserRequest r) {
        var user = AppUser.create(r.userName(), r.email(), r.displayName(), roleIds(r.roleCodes()));
        var taken = IdentityErrors.userExists(user.getUserName());
        if (store.first(AppUser.class, "select u from AppUser u where u.userName in (?1, ?2) or u.email in (?1, ?2)", user.getUserName(), user.getEmail()) != null) {
            throw taken.toException();
        }
        approvals.apply(user, AppUser.RECORD_TYPE);
        user.applyIfApproved(store::flush);
        store.add(user);
        auth.addCredential(user, r.initialPassword(), true);
        store.flushOr(taken);
        return dto(user);
    }

    public UserDto setUserRoles(UUID id, List<String> roleCodes) {
        var roles = roleIds(roleCodes);
        return withUser(id, u -> {
            u.proposeRoles(roles, store::flush);
            approvals.apply(u, AppUser.RECORD_TYPE);
            u.applyIfApproved(store::flush);
        });
    }

    public UserDto approveUser(UUID id, String remarks) {
        return withUser(id, u -> {
            notSelf(u);
            u.approve(CurrentUser.userName(), remarks);
            u.applyIfApproved(store::flush);
        });
    }

    public UserDto rejectUser(UUID id, String remarks) {
        return withUser(id, u -> {
            notSelf(u);
            u.reject(CurrentUser.userName(), remarks);
            u.dropProposal();
        });
    }

    public UserDto lockUser(UUID id, String reason) {
        return withCredential(id, (user, credential) -> {
            if (reason == null || reason.isBlank() || reason.trim().length() > 200) {
                throw IdentityErrors.TEXT_INVALID.toException();
            }
            credential.lock(reason.trim(), now());
            auth.revokeSessions(user.getId(), "Account locked");
            event(SecurityEvent.Kind.Locked, user, reason.trim());
        });
    }

    public UserDto unlockUser(UUID id) {
        return withCredential(id, (user, credential) -> {
            notSelf(user);
            credential.unlock();
            event(SecurityEvent.Kind.Unlocked, user, null);
        });
    }

    public UserDto setUserDisabled(UUID id, boolean disabled) {
        return withCredential(id, (user, credential) -> {
            if (!disabled) {
                notSelf(user);
            }
            user.setDisabled(disabled);
            if (disabled) {
                auth.revokeSessions(user.getId(), "Account disabled");
                event(SecurityEvent.Kind.SessionsRevoked, user, "Account disabled");
            } else {
                event(SecurityEvent.Kind.Enabled, user, null);
            }
        });
    }

    /** A temporary password the user must change at next sign-in; ends the user's sessions and unlocks the account. */
    public UserDto resetPassword(UUID id, String temporaryPassword) {
        return withCredential(id, (user, credential) -> {
            notSelf(user); // use change-password for your own
            auth.setPassword(user, credential, temporaryPassword, true);
            credential.unlock();
            event(SecurityEvent.Kind.PasswordReset, user, null);
        });
    }

    public UserDto revokeSessions(UUID id) {
        return withCredential(id, (user, credential) -> {
            auth.revokeSessions(user.getId(), "Revoked by administrator");
            event(SecurityEvent.Kind.SessionsRevoked, user, null);
        });
    }

    public UserDto setPasswordNeverExpires(UUID id, boolean neverExpires) {
        return withCredential(id, (user, credential) -> {
            notSelf(user);
            credential.setPasswordNeverExpires(neverExpires);
            event(SecurityEvent.Kind.PasswordExpiryChanged, user, neverExpires ? "Never expires" : "Expires");
        });
    }

    public List<RoleDto> listRoles() {
        return store.list(Role.class, "select r from Role r order by r.code").stream().map(UserAdminService::dto).toList();
    }

    public RoleDto getRole(UUID id) {
        var role = store.find(Role.class, id);
        if (role == null) {
            throw IdentityErrors.roleNotFound(id.toString()).toException();
        }
        return dto(role);
    }

    public RoleDto createRole(CreateRoleRequest r) {
        checkPermissions(r.permissions());
        var role = Role.create(r.code(), r.name(), r.permissions());
        if (store.byCode(Role.class, role.getCode()) != null) {
            throw IdentityErrors.roleExists(role.getCode()).toException();
        }
        approvals.apply(role, Role.RECORD_TYPE);
        role.applyIfApproved(store::flush);
        store.add(role);
        store.flushOr(IdentityErrors.roleExists(role.getCode()));
        return dto(role);
    }

    public RoleDto setRolePermissions(UUID id, List<String> permissions) {
        checkPermissions(permissions);
        return withRole(id, r -> {
            r.proposePermissions(permissions, store::flush);
            approvals.apply(r, Role.RECORD_TYPE);
            r.applyIfApproved(store::flush);
        });
    }

    public RoleDto approveRole(UUID id, String remarks) {
        return withRole(id, r -> {
            r.approve(CurrentUser.userName(), remarks);
            r.applyIfApproved(store::flush);
        });
    }

    public RoleDto rejectRole(UUID id, String remarks) {
        return withRole(id, r -> {
            r.reject(CurrentUser.userName(), remarks);
            r.dropProposal();
        });
    }

    /** Every permission a role can grant now: those of the switched-on modules. */
    public List<PermissionDto> permissions() {
        return registry.enabled().stream().flatMap(m -> m.permissions().stream().map(p -> new PermissionDto(m.code(), p)))
            .sorted(Comparator.comparing(PermissionDto::permission)).toList();
    }

    /** Newest first; "from" counts, "to" does not. */
    public List<SecurityEventDto> securityEvents(UUID userId, OffsetDateTime from, OffsetDateTime to, Integer take) {
        var limit = Math.clamp(take == null ? 200 : take, 1, 1000);
        var first = from == null ? OffsetDateTime.of(1970, 1, 1, 0, 0, 0, 0, ZoneOffset.UTC) : from;
        var end = to == null ? OffsetDateTime.of(9999, 1, 1, 0, 0, 0, 0, ZoneOffset.UTC) : to;
        var period = "select e from SecurityEvent e where e.at >= ?1 and e.at < ?2";
        var found = userId == null
            ? store.top(SecurityEvent.class, limit, period + " order by e.at desc", first, end)
            : store.top(SecurityEvent.class, limit, period + " and e.userId = ?3 order by e.at desc", first, end, userId);
        return found.stream().map(SecurityEventDto::of).toList();
    }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private static void notSelf(AppUser user) {
        if (user.getUserName().equalsIgnoreCase(CurrentUser.userName())) {
            throw IdentityErrors.CANNOT_APPROVE_SELF.toException();
        }
    }

    private void event(SecurityEvent.Kind kind, AppUser user, String detail) {
        store.add(new SecurityEvent(kind, user.getId(), user.getUserName(), CurrentUser.userName(), CurrentUser.ip(), detail, now()));
    }

    private void checkPermissions(List<String> names) {
        var unknown = names == null || names.isEmpty() ? List.of("(none given)") : auth.unknownPermissions(names);
        if (!unknown.isEmpty()) {
            throw IdentityErrors.permissionsUnknown(unknown).toException();
        }
    }

    /** Only roles approved at least once can be given. */
    private List<UUID> roleIds(List<String> codes) {
        var wanted = (codes == null ? List.<String>of() : codes).stream().map(c -> c.trim().toUpperCase()).filter(c -> !c.isEmpty()).distinct().toList();
        if (wanted.isEmpty()) {
            throw IdentityErrors.NO_ROLES.toException();
        }
        var found = store.list(Role.class, "select r from Role r where r.code in ?1 and r.activatedAt is not null", wanted);
        var known = found.stream().map(Role::getCode).toList();
        var missing = wanted.stream().filter(c -> !known.contains(c)).toList();
        if (!missing.isEmpty()) {
            throw IdentityErrors.roleNotFound(String.join(", ", missing)).toException();
        }
        return found.stream().map(Role::getId).toList();
    }

    private Map<UUID, String> roleCodes() {
        return store.list(Role.class, "select r from Role r").stream().collect(Collectors.toMap(Role::getId, Role::getCode));
    }

    private UserDto withUser(UUID id, Consumer<AppUser> action) {
        var user = store.lock(AppUser.class, id);
        if (user == null) {
            throw IdentityErrors.userNotFound(id).toException();
        }
        action.accept(user);
        store.flush();
        return dto(user);
    }

    private UserDto withCredential(UUID id, BiConsumer<AppUser, UserCredential> action) {
        return withUser(id, user -> {
            var credential = store.find(UserCredential.class, id);
            if (credential == null) {
                throw IdentityErrors.userNotFound(id).toException();
            }
            action.accept(user, credential);
        });
    }

    private RoleDto withRole(UUID id, Consumer<Role> action) {
        var role = store.lock(Role.class, id);
        if (role == null) {
            throw IdentityErrors.roleNotFound(id.toString()).toException();
        }
        action.accept(role);
        store.flush();
        return dto(role);
    }

    private UserDto dto(AppUser user) {
        return dto(user, store.find(UserCredential.class, user.getId()), roleCodes());
    }

    private static UserDto dto(AppUser u, UserCredential c, Map<UUID, String> codes) {
        Function<List<UUID>, List<String>> names = ids -> ids.stream().map(id -> codes.getOrDefault(id, id.toString())).sorted().toList();
        return new UserDto(u.getId(), u.getUserName(), u.getEmail(), u.getDisplayName(), u.isDisabled(), c != null && c.isLocked(), c == null ? null : c.getLockReason(),
            c != null && c.isPasswordNeverExpires(), c == null ? null : c.getLastLoginAt(), u.getActivatedAt(), names.apply(u.activeRoleIds()), names.apply(u.proposedRoleIds()),
            u.getStatus(), u.getCreatedBy(), u.getVerifiedBy(), u.getVerifiedAt(), u.getVerifierRemarks(), u.getMaker());
    }

    private static RoleDto dto(Role r) {
        return new RoleDto(r.getId(), r.getCode(), r.getName(), r.getActivatedAt(), r.activePermissions().stream().sorted().toList(),
            r.proposedPermissions().stream().sorted().toList(), r.getStatus(), r.getCreatedBy(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getMaker());
    }
}
