package com.zen36.identity.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.identity.application.AuthDtos.ChangePasswordRequest;
import com.zen36.identity.application.AuthDtos.LoginRequest;
import com.zen36.identity.application.AuthDtos.MeDto;
import com.zen36.identity.application.AuthDtos.ModuleEntitlementDto;
import com.zen36.identity.application.AuthDtos.RefreshRequest;
import com.zen36.identity.application.AuthDtos.TokenResponse;
import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.PasswordHistoryEntry;
import com.zen36.identity.domain.RefreshToken;
import com.zen36.identity.domain.Role;
import com.zen36.identity.domain.SecurityEvent;
import com.zen36.identity.domain.UserCredential;
import com.zen36.identity.infrastructure.CredentialRepository;
import com.zen36.identity.infrastructure.PasswordHistoryRepository;
import com.zen36.identity.infrastructure.RefreshTokenRepository;
import com.zen36.identity.infrastructure.RoleRepository;
import com.zen36.identity.infrastructure.UserRepository;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.security.TokenService;
import com.zen36.sharedkernel.Error;
import com.zen36.sharedkernel.Ids;
import com.zen36.sharedkernel.SignInGate;
import jakarta.persistence.EntityManager;
import java.security.SecureRandom;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Base64;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.TreeSet;
import java.util.UUID;
import org.springframework.data.domain.Limit;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Login, refresh, logout, password change and /me with the same rules as AuthService in .NET. Failures that must be
 * recorded (failed logins, lockouts, reuse detection) are kept: a refused request still commits its security event.
 */
@Service
@Transactional(noRollbackFor = Error.DomainException.class)
public class AuthService {

    private static final String SUPERVISION_PREFIX = "supervised:";
    private static final SecureRandom RANDOM = new SecureRandom();

    private final UserRepository users;
    private final RoleRepository roles;
    private final CredentialRepository credentials;
    private final RefreshTokenRepository refreshTokens;
    private final PasswordHistoryRepository history;
    private final EntityManager em;
    private final TokenService tokens;
    private final ModuleRegistry registry;
    private final Live<IamOptions> options;
    private final OrganisationService organisation;
    private final List<SignInGate> gates;
    private final PasswordHasher hasher;

    public AuthService(UserRepository users, RoleRepository roles, CredentialRepository credentials, RefreshTokenRepository refreshTokens,
                       PasswordHistoryRepository history, EntityManager em, TokenService tokens, ModuleRegistry registry, Live<IamOptions> options,
                       OrganisationService organisation, List<SignInGate> gates) {
        this.users = users;
        this.roles = roles;
        this.credentials = credentials;
        this.refreshTokens = refreshTokens;
        this.history = history;
        this.em = em;
        this.tokens = tokens;
        this.registry = registry;
        this.options = options;
        this.organisation = organisation;
        this.gates = gates;
        this.hasher = new PasswordHasher(options.get().passwordHashIterations());
    }

    private static OffsetDateTime now() {
        return OffsetDateTime.now(ZoneOffset.UTC);
    }

    public TokenResponse login(LoginRequest request) {
        var name = request.userName() == null ? "" : request.userName().trim().toLowerCase();
        var password = request.password() == null ? "" : request.password();
        var now = now();
        var ip = CurrentUser.ip();
        var user = !name.isEmpty() && name.length() <= 254 ? users.findByNameOrEmail(name).orElse(null) : null;
        var credential = user == null ? null : credentials.findById(user.getId()).orElse(null);
        if (user == null || credential == null) {
            hasher.hash(password); // same cost as a real check: no timing hint
            em.persist(new SecurityEvent(SecurityEvent.Kind.LoginFailed, null, name, null, ip, "Unknown user", now));
            throw IdentityErrors.INVALID_CREDENTIALS.toException();
        }

        var check = hasher.verify(credential.getPasswordHash(), password);
        if (!check.ok()) {
            var locked = credential.recordFailure(options.get().maxFailedLogins(), now);
            em.persist(new SecurityEvent(SecurityEvent.Kind.LoginFailed, user.getId(), user.getUserName(), null, ip, "Attempt " + credential.getFailedAttempts(), now));
            if (locked) {
                em.persist(new SecurityEvent(SecurityEvent.Kind.LockedOut, user.getId(), user.getUserName(), null, ip, credential.getLockReason(), now));
            }
            throw IdentityErrors.INVALID_CREDENTIALS.toException();
        }

        // Right password: only now say why the account cannot sign in.
        if (credential.isLocked()) {
            throw IdentityErrors.ACCOUNT_LOCKED.toException();
        }
        if (!user.canSignIn()) {
            throw IdentityErrors.ACCOUNT_INACTIVE.toException();
        }
        if (isClosed(user)) {
            em.persist(new SecurityEvent(SecurityEvent.Kind.LoginFailed, user.getId(), user.getUserName(), null, ip, "Left or suspended", now));
            throw IdentityErrors.ACCOUNT_CLOSED.toException();
        }
        if (check.needsRehash()) {
            credential.rehash(hasher.hash(password));
        }
        credential.recordSuccess(now, options.get().passwordExpiryDays());
        em.persist(new SecurityEvent(SecurityEvent.Kind.LoginSucceeded, user.getId(), user.getUserName(), null, ip, null, now));
        return issue(user, credential, Ids.newId());
    }

    /** Another module says that this person must not sign in now. */
    boolean isClosed(AppUser user) { return gates.stream().anyMatch(g -> g.isClosed(user.getUserName().toLowerCase())); }

    public TokenResponse refresh(RefreshRequest request) {
        var now = now();
        var ip = CurrentUser.ip();
        var token = request.refreshToken() == null || request.refreshToken().isBlank() ? null
            : refreshTokens.findByTokenHash(PasswordHasher.hashToken(request.refreshToken())).orElse(null);
        if (token == null) {
            throw IdentityErrors.REFRESH_INVALID.toException();
        }
        var user = users.findById(token.getUserId()).orElse(null);
        if (token.isRevoked() && "Replaced".equals(token.getRevokeReason())) {
            // A replaced token came back: someone else holds a copy. End every session of this family.
            refreshTokens.active(token.getUserId(), token.getFamilyId()).forEach(t -> t.revoke("Reuse detected", now));
            em.persist(new SecurityEvent(SecurityEvent.Kind.RefreshReuseDetected, token.getUserId(), user == null ? "?" : user.getUserName(), null, ip,
                "Family " + token.getFamilyId(), now));
            throw IdentityErrors.REFRESH_INVALID.toException();
        }

        var credential = credentials.findById(token.getUserId()).orElse(null);
        if (!token.isActive(now) || user == null || !user.canSignIn() || credential == null || credential.isLocked() || isClosed(user)) {
            throw IdentityErrors.REFRESH_INVALID.toException();
        }

        var idle = options.get().idleTimeoutMinutes() > 0 && token.getCreatedAt().plusMinutes(options.get().idleTimeoutMinutes()).isBefore(now);
        var started = refreshTokens.familyStartedAt(token.getFamilyId());
        var tooOld = options.get().sessionMaxHours() > 0 && started != null && started.plusHours(options.get().sessionMaxHours()).isBefore(now);
        if (idle || tooOld) {
            var reason = idle ? "Idle timeout" : "Session limit";
            refreshTokens.active(token.getUserId(), token.getFamilyId()).forEach(t -> t.revoke(reason, now));
            em.persist(new SecurityEvent(SecurityEvent.Kind.SessionExpired, user.getId(), user.getUserName(), null, ip, reason, now));
            throw IdentityErrors.SESSION_EXPIRED.toException();
        }

        token.revoke("Replaced", now);
        return issue(user, credential, token.getFamilyId());
    }

    /** Same answer either way. */
    public void logout(RefreshRequest request) {
        if (request.refreshToken() == null || request.refreshToken().isBlank()) {
            return;
        }
        refreshTokens.findByTokenHash(PasswordHasher.hashToken(request.refreshToken())).ifPresent(token -> {
            var now = now();
            refreshTokens.active(token.getUserId(), token.getFamilyId()).forEach(t -> t.revoke("Logged out", now));
            var caller = CurrentUser.get();
            em.persist(new SecurityEvent(SecurityEvent.Kind.LoggedOut, token.getUserId(), caller == null || caller.userName() == null ? "?" : caller.userName(),
                null, CurrentUser.ip(), null, now));
        });
    }

    public void changePassword(ChangePasswordRequest request) {
        var user = current();
        var credential = user == null ? null : credentials.findById(user.getId()).orElse(null);
        if (credential == null || !hasher.verify(credential.getPasswordHash(), request.currentPassword() == null ? "" : request.currentPassword()).ok()) {
            throw IdentityErrors.INVALID_CREDENTIALS.toException();
        }
        setPassword(user, credential, request.newPassword(), false);
        var now = now();
        em.persist(new SecurityEvent(SecurityEvent.Kind.PasswordChanged, user.getId(), user.getUserName(), null, CurrentUser.ip(), null, now));
    }

    /** Rules, reuse check, new hash and history row; ends every session of the user. */
    public void setPassword(AppUser user, UserCredential credential, String password, boolean mustChange) {
        var problem = passwordProblem(password, user.getUserName());
        if (problem != null) {
            throw problem.toException();
        }
        var keep = options.get().passwordHistory();
        var recent = history.findByUserIdOrderByChangedAtDesc(user.getId(), Limit.of(Math.max(1, keep)));
        if (hasher.verify(credential.getPasswordHash(), password).ok() || recent.stream().anyMatch(h -> hasher.verify(h.getPasswordHash(), password).ok())) {
            throw IdentityErrors.passwordReused(keep).toException();
        }
        var now = now();
        var hash = hasher.hash(password);
        credential.setPassword(hash, mustChange, now);
        em.persist(new PasswordHistoryEntry(user.getId(), hash, now));
        revokeSessions(user.getId(), "Password changed");
    }

    /** First credential of a new user, checked against the password rules. */
    public void addCredential(AppUser user, String password, boolean mustChange) {
        var problem = passwordProblem(password, user.getUserName());
        if (problem != null) {
            throw problem.toException();
        }
        var now = now();
        var hash = hasher.hash(password);
        em.persist(new UserCredential(user.getId(), hash, mustChange, now));
        em.persist(new PasswordHistoryEntry(user.getId(), hash, now));
    }

    public void revokeSessions(UUID userId, String reason) {
        var now = now();
        refreshTokens.active(userId, null).forEach(t -> t.revoke(reason, now));
    }

    /** Names that no switched-on module has ("*" and "supervised:&lt;module&gt;" are fine). */
    public List<String> unknownPermissions(java.util.Collection<String> names) {
        var known = registry.permissions();
        return names.stream().map(String::trim).filter(p -> !p.equals(Role.ALL_PERMISSIONS) && !known.contains(p)
            && !(p.startsWith(SUPERVISION_PREFIX) && registry.isEnabled(p.substring(SUPERVISION_PREFIX.length())))).distinct().toList();
    }

    @Transactional(readOnly = true)
    public MeDto me() {
        var modules = registry.enabled().stream().map(m -> new ModuleEntitlementDto(m.code(), m.name())).toList();
        var user = current();
        if (user == null) {
            // Dev user without a local user: the token's (header's) view only.
            var caller = CurrentUser.get();
            var granted = registry.permissions().stream().filter(caller::has).sorted().toList();
            return new MeDto(caller.userName(), null, null, false, granted, modules, caller.orgUnits(), options.get().branches());
        }
        var credential = credentials.findById(user.getId()).orElse(null);
        var mustChange = credential != null && credential.mustChangePassword();
        return new MeDto(user.getUserName(), user.getDisplayName(), user.getEmail(), mustChange, mustChange ? List.of() : permissionsFor(user), modules,
            organisation.effectiveScope(user.getId()), options.get().branches());
    }

    /** What the user's approved, live roles grant among the switched-on modules ("*" = all), like PermissionResolver. */
    List<String> permissionsFor(AppUser user) {
        var granted = new TreeSet<String>();
        roles.findAllById(user.activeRoleIds()).stream().filter(Role::isLive).forEach(r -> granted.addAll(r.activePermissions()));
        var available = registry.permissions();
        var result = new TreeSet<String>();
        if (granted.contains(Role.ALL_PERMISSIONS)) {
            result.addAll(available);
        } else {
            granted.stream().filter(available::contains).forEach(result::add);
        }
        granted.stream().filter(p -> p.startsWith(SUPERVISION_PREFIX) && registry.isEnabled(p.substring(SUPERVISION_PREFIX.length()))).forEach(result::add);
        return List.copyOf(result);
    }

    Error passwordProblem(String password, String userName) {
        var min = Math.max(8, options.get().passwordMinLength());
        var weak = password == null || password.length() < min || password.length() > 128 || password.toLowerCase().contains(userName.toLowerCase())
            || (options.get().passwordRequireLetter() && password.chars().noneMatch(Character::isLetter))
            || (options.get().passwordRequireDigit() && password.chars().noneMatch(Character::isDigit))
            || (options.get().passwordRequireUppercase() && password.chars().noneMatch(Character::isUpperCase))
            || (options.get().passwordRequireLowercase() && password.chars().noneMatch(Character::isLowerCase))
            || (options.get().passwordRequireSymbol() && password.chars().allMatch(Character::isLetterOrDigit));
        if (!weak) {
            return null;
        }
        var needs = new ArrayList<String>(List.of("at least " + min + " characters"));
        if (options.get().passwordRequireLetter()) needs.add("a letter");
        if (options.get().passwordRequireUppercase()) needs.add("an upper-case letter");
        if (options.get().passwordRequireLowercase()) needs.add("a lower-case letter");
        if (options.get().passwordRequireDigit()) needs.add("a digit");
        if (options.get().passwordRequireSymbol()) needs.add("a symbol");
        return IdentityErrors.passwordWeak(String.join(", ", needs));
    }

    private AppUser current() {
        var caller = CurrentUser.get();
        return caller == null || caller.userName() == null ? null : users.findByNameOrEmail(caller.userName().toLowerCase()).orElse(null);
    }

    private TokenResponse issue(AppUser user, UserCredential credential, UUID familyId) {
        var now = now();
        var granted = credential.mustChangePassword() ? List.<String>of() : permissionsFor(user);
        var expires = now.plusMinutes(Math.clamp(options.get().accessTokenMinutes(), 1, 60));
        var claims = new LinkedHashMap<String, Object>();
        claims.put("sub", user.getId().toString());
        claims.put("name", user.getUserName());
        claims.put("email", user.getEmail());
        claims.put("jti", UUID.randomUUID().toString().replace("-", ""));
        claims.put("permission", granted);
        var units = organisation.effectiveScope(user.getId());
        if (units != null) {
            claims.put("org_unit", units);
        }
        if (credential.mustChangePassword()) {
            claims.put("pwd_change", true);
        }
        var access = tokens.issue(claims, now.toInstant(), expires.toInstant());
        var bytes = new byte[32];
        RANDOM.nextBytes(bytes);
        var refresh = Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
        var refreshExpires = now.plusDays(options.get().refreshTokenDays());
        em.persist(new RefreshToken(user.getId(), familyId, PasswordHasher.hashToken(refresh), now, refreshExpires, CurrentUser.ip()));
        return new TokenResponse(access, expires, refresh, refreshExpires, "Bearer", credential.mustChangePassword());
    }
}
