using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Domain;

public static class IdentityErrors
{
    public static readonly Error TextInvalid = Error.Validation(
        "iam.text_invalid", "User names 3 to 50 characters (letters, digits, . _ -); role codes 2 to 30 (letters, digits, _ -); names 1 to 100; valid e-mail.");

    /// <summary>Same answer for an unknown user and a wrong password, so user names cannot be probed.</summary>
    public static readonly Error InvalidCredentials = Error.Unauthorized("iam.invalid_credentials", "User name or password is wrong.");

    public static readonly Error AccountLocked = Error.Unauthorized("iam.account_locked", "The account is locked. Ask an administrator to unlock it.");

    public static readonly Error AccountClosed = Error.Unauthorized("iam.account_closed", "This account is closed while you do not work here. Ask HR.");

    public static readonly Error AccountInactive = Error.Unauthorized("iam.account_inactive", "The account is disabled or not approved yet.");

    public static readonly Error RefreshInvalid = Error.Unauthorized("iam.refresh_invalid", "The refresh token is not valid. Sign in again.");

    public static readonly Error BootstrapClosed = Error.Rule("iam.bootstrap_closed", "Set-up is closed: users exist, or Iam:BootstrapToken is not set or does not match.");

    public static readonly Error ExternalSignIn = Error.Rule("iam.external_sign_in", "Sign-in is handled by the external identity provider (Auth:Mode External).");

    public static readonly Error CannotApproveSelf = Error.Rule("iam.cannot_approve_self", "Nobody approves changes to their own account.");

    public static readonly Error NoRoles = Error.Validation("iam.no_roles", "Give at least one role.");

    public static Error PasswordWeak(string rules) => Error.Validation(
        "iam.password_weak", $"Passwords need {rules}, at most 128 characters, and must not contain the user name.");

    public static readonly Error SessionExpired = Error.Unauthorized("iam.session_expired", "Session ended (inactive too long, or older than the session limit). Sign in again.");

    public static Error PasswordReused(int history) => Error.Validation("iam.password_reused", $"Use a password different from your last {history}.");

    public static Error UserNotFound(Guid id) => Error.NotFound("iam.user_not_found", $"User {id} was not found.");

    public static Error UserExists(string userName) => Error.Conflict("iam.user_exists", $"User name or e-mail {userName} is already used.");

    public static Error RoleNotFound(string what) => Error.NotFound("iam.role_not_found", $"Role {what} was not found.");

    public static Error RoleExists(string code) => Error.Conflict("iam.role_exists", $"Role {code} already exists.");

    public static Error PermissionsUnknown(IEnumerable<string> names) =>
        Error.Validation("iam.permissions_unknown", $"Unknown permissions (or their module is switched off): {string.Join(", ", names)}.");

    internal static bool Code(string? value, int min, int max, string extra) =>
        value is not null && value.Trim().Length >= min && value.Trim().Length <= max && value.Trim().All(c => char.IsAsciiLetterOrDigit(c) || extra.Contains(c));

    internal static bool Required(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static bool Email(string? email) =>
        email is { Length: <= 254 } && !email.Contains(' ') && email.IndexOf('@') is var at && at > 0 && at == email.LastIndexOf('@') && email.IndexOf('.', at) > at + 1 && !email.EndsWith('.');
}

/// <summary>
/// A person who signs in. Admin changes (new user, role changes) are maker-checker ("core.user"): until approved, a new user
/// cannot sign in and an existing one keeps the roles approved before. Passwords and sign-in state live in
/// <see cref="UserCredential"/>, outside the audit log.
/// </summary>
public sealed class AppUser : ApprovableEntity
{
    public const string RecordType = "core.user";

    private readonly List<UserRole> _roles = [];

    private AppUser() { } // EF Core

    public string UserName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public bool IsDisabled { get; private set; }

    /// <summary>Set when first approved; null means the user never could sign in.</summary>
    public DateTimeOffset? ActivatedAt { get; private set; }

    public IReadOnlyList<UserRole> Roles => _roles;

    public IEnumerable<Guid> ActiveRoleIds => _roles.Where(r => !r.IsProposed).Select(r => r.RoleId);

    public IEnumerable<Guid> ProposedRoleIds => _roles.Where(r => r.IsProposed).Select(r => r.RoleId);

    public bool CanSignIn => ActivatedAt is not null && !IsDisabled && !IsDeleted;

    public static Result<AppUser> Create(string userName, string email, string displayName, IReadOnlyCollection<Guid> roleIds)
    {
        if (!IdentityErrors.Code(userName, 3, 50, "._-") || !IdentityErrors.Required(displayName, 100))
        {
            return IdentityErrors.TextInvalid;
        }

        if (!IdentityErrors.Email(email?.Trim()))
        {
            return IdentityErrors.TextInvalid;
        }

        if (roleIds.Count == 0)
        {
            return IdentityErrors.NoRoles;
        }

        var user = new AppUser { UserName = userName.Trim().ToLowerInvariant(), Email = email!.Trim().ToLowerInvariant(), DisplayName = displayName.Trim() };
        user.SetProposed(roleIds);
        return user;
    }

    /// <summary>The new role set waits for approval; the current one stays in force meanwhile.</summary>
    public Result ProposeRoles(IReadOnlyCollection<Guid> roleIds)
    {
        if (roleIds.Count == 0)
        {
            return IdentityErrors.NoRoles;
        }

        SetProposed(roleIds);
        MarkEdited();
        return Result.Success();
    }

    /// <summary>Call after Approve / AutoApprove: the proposed roles take over.</summary>
    public void ApplyIfApproved(DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Approved || !_roles.Any(r => r.IsProposed))
        {
            return;
        }

        _roles.RemoveAll(r => !r.IsProposed);
        foreach (var role in _roles)
        {
            role.IsProposed = false;
        }

        ActivatedAt ??= now;
    }

    /// <summary>Call after Reject: the proposal is dropped, the approved roles stay.</summary>
    public void DropProposal() => _roles.RemoveAll(r => r.IsProposed);

    public void SetDisabled(bool disabled) => IsDisabled = disabled;

    private void SetProposed(IReadOnlyCollection<Guid> roleIds)
    {
        _roles.RemoveAll(r => r.IsProposed);
        foreach (var id in roleIds.Distinct())
        {
            _roles.Add(new UserRole(Id, id));
        }
    }
}

public sealed class UserRole : Entity
{
    private UserRole() { } // EF Core

    internal UserRole(Guid userId, Guid roleId)
    {
        UserId = userId;
        RoleId = roleId;
        IsProposed = true;
    }

    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    /// <summary>True while waiting for approval; approved rows are the ones in force.</summary>
    public bool IsProposed { get; internal set; }
}

/// <summary>
/// A named set of permissions ("core.role", maker-checker). "*" grants every permission of the switched-on modules.
/// A permission change waits for approval; the approved set stays in force meanwhile.
/// </summary>
public sealed class Role : ApprovableEntity
{
    public const string RecordType = "core.role";

    public const string AllPermissions = "*";

    private readonly List<RolePermission> _permissions = [];

    private Role() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DateTimeOffset? ActivatedAt { get; private set; }

    public IReadOnlyList<RolePermission> Permissions => _permissions;

    public IEnumerable<string> ActivePermissions => _permissions.Where(p => !p.IsProposed).Select(p => p.Permission);

    public IEnumerable<string> ProposedPermissions => _permissions.Where(p => p.IsProposed).Select(p => p.Permission);

    public static Result<Role> Create(string code, string name, IReadOnlyCollection<string> permissions)
    {
        if (!IdentityErrors.Code(code, 2, 30, "_-") || !IdentityErrors.Required(name, 100))
        {
            return IdentityErrors.TextInvalid;
        }

        var role = new Role { Code = code.Trim().ToUpperInvariant(), Name = name.Trim() };
        role.SetProposed(permissions);
        return role;
    }

    public Result ProposePermissions(IReadOnlyCollection<string> permissions)
    {
        SetProposed(permissions);
        MarkEdited();
        return Result.Success();
    }

    public void ApplyIfApproved(DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Approved)
        {
            return;
        }

        if (_permissions.Any(p => p.IsProposed) || ActivatedAt is null)
        {
            _permissions.RemoveAll(p => !p.IsProposed);
            foreach (var p in _permissions)
            {
                p.IsProposed = false;
            }
        }

        ActivatedAt ??= now;
    }

    public void DropProposal() => _permissions.RemoveAll(p => p.IsProposed);

    private void SetProposed(IReadOnlyCollection<string> permissions)
    {
        _permissions.RemoveAll(p => p.IsProposed);
        foreach (var p in permissions.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct(StringComparer.Ordinal))
        {
            _permissions.Add(new RolePermission(Id, p));
        }
    }
}

public sealed class RolePermission : Entity
{
    private RolePermission() { } // EF Core

    internal RolePermission(Guid roleId, string permission)
    {
        RoleId = roleId;
        Permission = permission;
        IsProposed = true;
    }

    public Guid RoleId { get; private set; }

    public string Permission { get; private set; } = string.Empty;

    public bool IsProposed { get; internal set; }
}

/// <summary>Password and sign-in state of one user (key = user id). Not an audited entity: sign-in happens before anyone is signed in.</summary>
public sealed class UserCredential : Entity
{
    private UserCredential() { } // EF Core

    public UserCredential(Guid userId, string passwordHash, bool mustChange, DateTimeOffset now)
    {
        Id = userId;
        PasswordHash = passwordHash;
        MustChangePassword = mustChange;
        PasswordChangedAt = now;
    }

    public string PasswordHash { get; private set; } = string.Empty;

    public DateTimeOffset PasswordChangedAt { get; private set; }

    public bool MustChangePassword { get; private set; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    public string? LockReason { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public bool IsLocked => LockedAt is not null;

    /// <summary>For super users and service accounts: Iam:PasswordExpiryDays does not apply.</summary>
    public bool PasswordNeverExpires { get; private set; }

    public void SetPasswordNeverExpires(bool value) => PasswordNeverExpires = value;

    /// <returns>True when this failure locked the account.</returns>
    public bool RecordFailure(int maxAttempts, DateTimeOffset now)
    {
        if (IsLocked)
        {
            return false;
        }

        FailedAttempts++;
        if (FailedAttempts < maxAttempts)
        {
            return false;
        }

        Lock($"{FailedAttempts} wrong passwords in a row", now);
        return true;
    }

    public void RecordSuccess(DateTimeOffset now, int passwordExpiryDays)
    {
        FailedAttempts = 0;
        LastLoginAt = now;
        if (!PasswordNeverExpires && passwordExpiryDays > 0 && PasswordChangedAt.AddDays(passwordExpiryDays) <= now)
        {
            MustChangePassword = true;
        }
    }

    public void Lock(string reason, DateTimeOffset now)
    {
        LockedAt = now;
        LockReason = reason.Length > 200 ? reason[..200] : reason;
    }

    public void Unlock()
    {
        LockedAt = null;
        LockReason = null;
        FailedAttempts = 0;
    }

    public void SetPassword(string hash, bool mustChange, DateTimeOffset now)
    {
        PasswordHash = hash;
        MustChangePassword = mustChange;
        PasswordChangedAt = now;
    }

    /// <summary>Silent upgrade when the hash cost was raised.</summary>
    public void Rehash(string hash) => PasswordHash = hash;
}

public sealed class PasswordHistoryEntry : Entity
{
    private PasswordHistoryEntry() { } // EF Core

    public PasswordHistoryEntry(Guid userId, string passwordHash, DateTimeOffset changedAt)
    {
        UserId = userId;
        PasswordHash = passwordHash;
        ChangedAt = changedAt;
    }

    public Guid UserId { get; private set; }

    public string PasswordHash { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; private set; }
}

/// <summary>
/// One refresh token (only its SHA-256 is stored). Each refresh replaces it with a new one in the same family; presenting a
/// replaced token again means it was stolen, and the whole family is revoked.
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken() { } // EF Core

    public RefreshToken(Guid userId, Guid familyId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt, string? ip)
    {
        UserId = userId;
        FamilyId = familyId;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = expiresAt;
        CreatedByIp = ip;
    }

    public Guid UserId { get; private set; }

    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokeReason { get; private set; }

    public string? CreatedByIp { get; private set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(string reason, DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            RevokedAt = now;
            RevokeReason = reason;
        }
    }
}

public enum SecurityEventKind
{
    LoginSucceeded,
    LoginFailed,
    LockedOut,
    Locked,
    Unlocked,
    PasswordChanged,
    PasswordReset,
    LoggedOut,
    SessionsRevoked,
    RefreshReuseDetected,
    Bootstrap,
    PasswordExpiryChanged,
    SessionExpired,
    ScopeChanged,
    Enabled,
    AppKeyCreated,
    AppKeyRevoked,
    AppRefused,
}

/// <summary>Sign-in and account-security history (who, what, when, from where). Append-only.</summary>
public sealed class SecurityEvent : Entity
{
    private SecurityEvent() { } // EF Core

    public SecurityEvent(SecurityEventKind kind, Guid? userId, string userName, string? actor, string? ip, string? detail, DateTimeOffset at)
    {
        Kind = kind;
        UserId = userId;
        UserName = userName.Length > 100 ? userName[..100] : userName;
        Actor = actor;
        Ip = ip;
        Detail = detail is { Length: > 500 } ? detail[..500] : detail;
        At = at;
    }

    public SecurityEventKind Kind { get; private set; }

    public Guid? UserId { get; private set; }

    public string UserName { get; private set; } = string.Empty;

    /// <summary>Who did it when it was not the user (an administrator).</summary>
    public string? Actor { get; private set; }

    public string? Ip { get; private set; }

    public string? Detail { get; private set; }

    public DateTimeOffset At { get; private set; }
}
