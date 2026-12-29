package com.zen36.identity.application;

import com.zen36.identity.application.IdentityDtos.AppKeyDto;
import com.zen36.identity.application.IdentityDtos.ChangeConnectedAppRequest;
import com.zen36.identity.application.IdentityDtos.ConnectedAppDto;
import com.zen36.identity.application.IdentityDtos.CreateConnectedAppRequest;
import com.zen36.identity.application.IdentityDtos.NewAppKeyDto;
import com.zen36.identity.domain.AppKey;
import com.zen36.identity.domain.ConnectedApp;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.Role;
import com.zen36.identity.domain.SecurityEvent;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.AppKeySource;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.concurrent.ConcurrentHashMap;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Outside systems with a key of their own: who they are, what they may do, their keys, and the check of every call. As in .NET. */
// Not yet: one count of calls over several servers.
@Service
@Transactional
public class ConnectedAppService implements AppKeySource {

    private static final Answer INVALID = Answer.refused(401, "iam.app_key_invalid", "The key is wrong, expired or withdrawn, or the app is switched off.", 0);

    private record Count(long minute, int calls) { }

    private final Store store;
    private final ModuleRegistry registry;
    private final ApprovalPolicy approvals;
    /** Calls per app in the current minute, on this server; also keeps the log from filling up with the same refusal. */
    private final ConcurrentHashMap<String, Count> counts = new ConcurrentHashMap<>();

    public ConnectedAppService(Store store, ModuleRegistry registry, ApprovalPolicy approvals) {
        this.store = store;
        this.registry = registry;
        this.approvals = approvals;
    }

    public List<ConnectedAppDto> list() { return dtos(store.top(ConnectedApp.class, 500, "select a from ConnectedApp a order by a.createdAt desc")); }

    public ConnectedAppDto get(UUID id) { return dto(known(store.find(ConnectedApp.class, id), id)); }

    public ConnectedAppDto create(CreateConnectedAppRequest r) {
        var roleCode = r.roleCode() == null ? "" : r.roleCode().trim().toUpperCase();
        var role = store.byCode(Role.class, roleCode);
        if (role == null || !role.isLive()) {
            throw IdentityErrors.roleNotFound(roleCode).toException();
        }
        var app = ConnectedApp.create(r.code(), r.name(), r.contact(), role, r.requestsPerMinute(), r.allowedAddresses());
        approvals.apply(app, ConnectedApp.RECORD_TYPE);
        store.add(app);
        store.flushOr(IdentityErrors.appExists(app.getCode()));
        return dto(app);
    }

    public ConnectedAppDto change(UUID id, ChangeConnectedAppRequest r) {
        return with(id, a -> a.change(r.name(), r.contact(), r.requestsPerMinute(), r.allowedAddresses()));
    }

    public ConnectedAppDto approve(UUID id, String remarks) { return with(id, a -> a.approve(CurrentUser.userName(), remarks)); }

    public ConnectedAppDto reject(UUID id, String remarks) { return with(id, a -> a.reject(CurrentUser.userName(), remarks)); }

    public ConnectedAppDto setActive(UUID id, boolean active) { return with(id, a -> a.setActive(active)); }

    public NewAppKeyDto createKey(UUID id, int validDays) {
        var app = known(store.lock(ConnectedApp.class, id), id);
        var now = now();
        if (validDays < 1 || validDays > 730) {
            throw IdentityErrors.APP_KEY_DAYS.toException();
        }
        if (!app.isApproved()) {
            throw IdentityErrors.APP_NOT_APPROVED.toException();
        }
        if (keys(List.of(id)).stream().filter(k -> k.works(now)).count() >= ConnectedApp.MAX_LIVE_KEYS) {
            throw IdentityErrors.APP_TOO_MANY_KEYS.toException();
        }
        var made = AppKey.create(id, CurrentUser.userName(), validDays, now);
        store.add(made.row());
        event(SecurityEvent.Kind.AppKeyCreated, app, CurrentUser.userName(), CurrentUser.ip(), made.row().getPrefix() + ", " + validDays + " days");
        store.flush();
        return new NewAppKeyDto(made.key(), dto(app));
    }

    public ConnectedAppDto revokeKey(UUID id, UUID keyId) {
        var app = known(store.lock(ConnectedApp.class, id), id);
        var key = keys(List.of(id)).stream().filter(k -> k.getId().equals(keyId)).findFirst().orElseThrow(() -> IdentityErrors.appKeyNotFound(keyId).toException());
        if (key.getRevokedAt() == null) {
            key.revoke(CurrentUser.userName(), now());
            event(SecurityEvent.Kind.AppKeyRevoked, app, CurrentUser.userName(), CurrentUser.ip(), key.getPrefix());
        }
        return dto(app);
    }

    @Override
    public Answer check(String key, String address) {
        var prefix = AppKey.prefixOf(key);
        var row = prefix == null ? null : store.first(AppKey.class, "select k from AppKey k where k.prefix = ?1", prefix);
        var app = row == null || !row.matches(key) ? null : store.find(ConnectedApp.class, row.getAppId());
        if (app == null) {
            return INVALID;
        }
        var now = now();
        if (!row.works(now) || !app.mayCall()) {
            return refuse(app, INVALID, row.getRevokedAt() != null ? "Key withdrawn" : !row.works(now) ? "Key expired" : "App switched off", address, now);
        }
        if (!app.mayCallFrom(address)) {
            return refuse(app, Answer.refused(403, "iam.app_address", "This app may not call from this address.", 0), "Address not allowed", address, now);
        }
        if (next(app.signsAs(), now) > app.getRequestsPerMinute()) {
            var wait = 60 - (int) (now.toEpochSecond() % 60);
            return refuse(app, Answer.refused(429, "iam.app_too_many", "At most " + app.getRequestsPerMinute() + " requests a minute. Try again in " + wait + " seconds.", wait),
                "Over its limit", address, now);
        }
        row.used(address, now);
        return Answer.of(app.signsAs(), Set.copyOf(allowed(store.find(Role.class, app.getRoleId()))));
    }

    /** The same refusal is written once a minute at most. */
    private Answer refuse(ConnectedApp app, Answer answer, String why, String address, OffsetDateTime now) {
        if (next(app.signsAs() + " " + why + " " + address, now) == 1) {
            event(SecurityEvent.Kind.AppRefused, app, null, address, why);
        }
        return answer;
    }

    private int next(String what, OffsetDateTime now) {
        var minute = now.toEpochSecond() / 60;
        return counts.merge(what, new Count(minute, 1), (had, one) -> had.minute() == minute ? new Count(minute, had.calls() + 1) : one).calls();
    }

    private void event(SecurityEvent.Kind kind, ConnectedApp app, String actor, String ip, String detail) {
        store.add(new SecurityEvent(kind, null, app.signsAs(), actor, ip, detail, now()));
    }

    private List<String> allowed(Role role) {
        return role == null || !role.isLive() ? List.of() : role.activePermissions().stream()
            .filter(p -> !ConnectedApp.isForPeople(p) && (registry.permissions().contains(p) || p.startsWith(ApprovalPolicy.SUPERVISION_PREFIX))).sorted().toList();
    }

    private List<AppKey> keys(List<UUID> apps) { return store.list(AppKey.class, "select k from AppKey k where k.appId in ?1 order by k.createdAt desc", apps); }

    private static ConnectedApp known(ConnectedApp app, UUID id) {
        if (app == null) {
            throw IdentityErrors.appNotFound(id).toException();
        }
        return app;
    }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private ConnectedAppDto with(UUID id, Consumer<ConnectedApp> action) {
        var app = known(store.lock(ConnectedApp.class, id), id);
        action.accept(app);
        store.flush();
        return dto(app);
    }

    private ConnectedAppDto dto(ConnectedApp app) { return dtos(List.of(app)).getFirst(); }

    private List<ConnectedAppDto> dtos(List<ConnectedApp> apps) {
        var roles = store.list(Role.class, "select r from Role r where r.id in ?1", apps.stream().map(ConnectedApp::getRoleId).toList())
            .stream().collect(Collectors.toMap(Role::getId, r -> r));
        var keys = keys(apps.stream().map(ConnectedApp::getId).toList()).stream().collect(Collectors.groupingBy(AppKey::getAppId));
        var now = now();
        return apps.stream().map(a -> {
            var role = roles.get(a.getRoleId());
            var leftOut = role == null ? List.<String>of() : role.activePermissions().stream().filter(ConnectedApp::isForPeople).sorted().toList();
            var own = keys.getOrDefault(a.getId(), List.of()).stream().sorted(Comparator.comparing(AppKey::getCreatedAt).reversed())
                .map(k -> new AppKeyDto(k.getId(), k.getPrefix(), k.getCreatedBy(), k.getCreatedAt(), k.getExpiresAt(), k.getRevokedBy(), k.getRevokedAt(),
                    k.getLastUsedAt(), k.getLastAddress(), k.works(now))).toList();
            return new ConnectedAppDto(a.getId(), a.getCode(), a.getName(), a.getContact(), a.signsAs(), role == null ? "" : role.getCode(), role == null ? "" : role.getName(),
                allowed(role), leftOut, a.getRequestsPerMinute(), a.addresses(), a.isActive(), own, a.getStatus(), a.getCreatedBy(), a.getCreatedAt(), a.getVerifiedBy(),
                a.getVerifiedAt(), a.getVerifierRemarks(), a.getMaker());
        }).toList();
    }
}
