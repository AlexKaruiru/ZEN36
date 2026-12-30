using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>
/// What a user's approved roles grant, cut to the switched-on modules ("*" = all of them). Also answers External mode
/// (OIDC sign-in elsewhere, permissions from here), see <see cref="IUserPermissionSource"/>.
/// </summary>
public sealed class PermissionResolver(IIdentityRepository store, ModuleRegistry registry, IOptionsMonitor<IamOptions> options, IEnumerable<ISignInGate> gates) : IUserPermissionSource
{
    public async Task<IReadOnlyCollection<string>> ForUserAsync(AppUser user, CancellationToken cancellationToken)
    {
        var roles = await store.GetRolesAsync(user.ActiveRoleIds.ToList(), cancellationToken);
        var granted = roles.Where(r => r.ActivatedAt is not null && !r.IsDeleted).SelectMany(r => r.ActivePermissions).ToHashSet(StringComparer.Ordinal);
        var supervised = granted.Where(IsEnabledSupervision);
        return (granted.Contains(Role.AllPermissions) ? registry.Permissions : granted.Where(registry.Permissions.Contains))
            .Concat(supervised).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    public async Task<IReadOnlyCollection<string>?> GetPermissionsAsync(string userName, CancellationToken cancellationToken) =>
        await store.FindUserAsync(userName.Trim().ToLowerInvariant(), cancellationToken) is { CanSignIn: true } user && !await IsClosedAsync(user, cancellationToken)
            ? await ForUserAsync(user, cancellationToken) : null;

    /// <summary>Another module says that this person must not sign in now.</summary>
    public async Task<bool> IsClosedAsync(AppUser user, CancellationToken cancellationToken)
    {
        foreach (var gate in gates)
        {
            if (await gate.IsClosedAsync(user.UserName.ToLowerInvariant(), cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    public async Task<IReadOnlyCollection<string>?> GetOrgUnitsAsync(string userName, CancellationToken cancellationToken) =>
        await store.FindUserAsync(userName.Trim().ToLowerInvariant(), cancellationToken) is { } user ? await OrgScopeAsync(user.Id, cancellationToken) : [];

    /// <summary>Unknown names, or names of switched-off modules, among <paramref name="permissions"/> ("supervised:&lt;module&gt;" allowed).</summary>
    public IReadOnlyList<string> Unknown(IEnumerable<string> permissions) =>
        permissions.Select(p => p.Trim()).Where(p => p != Role.AllPermissions && !registry.Permissions.Contains(p) && !IsEnabledSupervision(p)).Distinct().ToList();

    /// <summary>Units the user may see (sub-units included); null = every unit (no scope rows, or Iam:Branches off).</summary>
    public async Task<IReadOnlyList<string>?> OrgScopeAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.Branches)
        {
            return null;
        }

        var assigned = (await store.GetScopeRowsAsync(userId, cancellationToken)).Select(r => r.OrgUnitId).ToHashSet();
        return assigned.Count == 0 ? null : OrganisationService.Expand(await store.ListOrgUnitsAsync(cancellationToken), assigned);
    }

    private bool IsEnabledSupervision(string entry) =>
        entry.StartsWith(Supervision.Prefix, StringComparison.Ordinal) && registry.IsEnabled(entry[Supervision.Prefix.Length..]);
}

/// <summary>
/// Sign-in: short-lived RS256 access token (permissions inside, so any service can check them alone) plus a rotating
/// refresh token stored only as a hash. Wrong passwords lock the account after Iam:MaxFailedLogins; every step is a
/// <see cref="SecurityEvent"/>.
/// </summary>
// Not yet: forgot-password by e-mail link, MFA (TOTP), sign-in from allowed IPs/terminals only, access token deny-list.
public sealed class AuthService(
    IIdentityRepository store,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher hasher,
    IAccessTokenIssuer issuer,
    PermissionResolver permissions,
    ModuleRegistry registry,
    ICurrentUser currentUser,
    IClock clock,
    IOptionsMonitor<IamOptions> options,
    IOptions<AuthOptions> authOptions) : IAuthService
{
    public async Task<Result<TokenResponse>> LoginAsync(LoginRequest request, string? ip, CancellationToken cancellationToken)
    {
        if (authOptions.Value.IsExternal)
        {
            return IdentityErrors.ExternalSignIn;
        }

        var name = (request.UserName ?? string.Empty).Trim().ToLowerInvariant();
        var now = clock.UtcNow;
        var o = options.CurrentValue;
        var user = name.Length is > 0 and <= 254 ? await store.FindUserAsync(name, cancellationToken) : null;
        var credential = user is null ? null : await store.GetCredentialAsync(user.Id, cancellationToken);
        if (user is null || credential is null)
        {
            _ = hasher.Hash(request.Password ?? string.Empty); // same cost as a real check: no timing hint
            store.Add(new SecurityEvent(SecurityEventKind.LoginFailed, null, name.Length > 100 ? name[..100] : name, null, ip, "Unknown user", now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        var (ok, rehash) = hasher.Verify(credential.PasswordHash, request.Password ?? string.Empty);
        if (!ok)
        {
            var locked = credential.RecordFailure(o.MaxFailedLogins, now);
            store.Add(new SecurityEvent(SecurityEventKind.LoginFailed, user.Id, user.UserName, null, ip, $"Attempt {credential.FailedAttempts}", now));
            if (locked)
            {
                store.Add(new SecurityEvent(SecurityEventKind.LockedOut, user.Id, user.UserName, null, ip, credential.LockReason, now));
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.InvalidCredentials;
        }

        // Right password: only now say why the account cannot sign in.
        if (credential.IsLocked)
        {
            return IdentityErrors.AccountLocked;
        }

        if (!user.CanSignIn)
        {
            return IdentityErrors.AccountInactive;
        }

        if (await permissions.IsClosedAsync(user, cancellationToken))
        {
            store.Add(new SecurityEvent(SecurityEventKind.LoginFailed, user.Id, user.UserName, null, ip, "Left or suspended", now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.AccountClosed;
        }

        if (rehash)
        {
            credential.Rehash(hasher.Hash(request.Password!));
        }

        credential.RecordSuccess(now, o.PasswordExpiryDays);
        store.Add(new SecurityEvent(SecurityEventKind.LoginSucceeded, user.Id, user.UserName, null, ip, null, now));
        return await IssueAsync(user, credential, Guid.CreateVersion7(), ip, cancellationToken);
    }

    public async Task<Result<TokenResponse>> RefreshAsync(RefreshRequest request, string? ip, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || await store.FindRefreshTokenAsync(HashToken(request.RefreshToken), cancellationToken) is not { } token)
        {
            return IdentityErrors.RefreshInvalid;
        }

        var user = await store.GetUserAsync(token.UserId, false, cancellationToken);
        if (token.RevokedAt is not null && token.RevokeReason == "Replaced")
        {
            // A replaced token came back: someone else holds a copy. End every session of this family.
            foreach (var t in await store.ActiveRefreshTokensAsync(token.UserId, token.FamilyId, cancellationToken))
            {
                t.Revoke("Reuse detected", now);
            }

            store.Add(new SecurityEvent(SecurityEventKind.RefreshReuseDetected, token.UserId, user?.UserName ?? "?", null, ip, $"Family {token.FamilyId}", now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.RefreshInvalid;
        }

        var credential = await store.GetCredentialAsync(token.UserId, cancellationToken);
        if (!token.IsActive(now) || user is not { CanSignIn: true } || credential is null || credential.IsLocked || await permissions.IsClosedAsync(user, cancellationToken))
        {
            return IdentityErrors.RefreshInvalid;
        }

        var o = options.CurrentValue;
        var idle = o.IdleTimeoutMinutes > 0 && token.CreatedAt.AddMinutes(o.IdleTimeoutMinutes) < now;
        var tooOld = o.SessionMaxHours > 0 && await store.FamilyStartedAtAsync(token.FamilyId, cancellationToken) is { } started && started.AddHours(o.SessionMaxHours) < now;
        if (idle || tooOld)
        {
            foreach (var t in await store.ActiveRefreshTokensAsync(token.UserId, token.FamilyId, cancellationToken))
            {
                t.Revoke(idle ? "Idle timeout" : "Session limit", now);
            }

            store.Add(new SecurityEvent(SecurityEventKind.SessionExpired, user.Id, user.UserName, null, ip, idle ? "Idle timeout" : "Session limit", now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return IdentityErrors.SessionExpired;
        }

        token.Revoke("Replaced", now);
        return await IssueAsync(user, credential, token.FamilyId, ip, cancellationToken);
    }

    public async Task<Result<bool>> LogoutAsync(RefreshRequest request, string? ip, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken) && await store.FindRefreshTokenAsync(HashToken(request.RefreshToken), cancellationToken) is { } token)
        {
            var now = clock.UtcNow;
            foreach (var t in await store.ActiveRefreshTokensAsync(token.UserId, token.FamilyId, cancellationToken))
            {
                t.Revoke("Logged out", now);
            }

            store.Add(new SecurityEvent(SecurityEventKind.LoggedOut, token.UserId, currentUser.UserName ?? "?", null, ip, null, now));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return true; // same answer either way
    }

    public async Task<Result<bool>> ChangePasswordAsync(ChangePasswordRequest request, string? ip, CancellationToken cancellationToken)
    {
        if (await CurrentAsync(cancellationToken) is not { } user || await store.GetCredentialAsync(user.Id, cancellationToken) is not { } credential)
        {
            return IdentityErrors.InvalidCredentials;
        }

        if (!hasher.Verify(credential.PasswordHash, request.CurrentPassword ?? string.Empty).Ok)
        {
            return IdentityErrors.InvalidCredentials;
        }

        var set = await SetPasswordAsync(user, credential, request.NewPassword, mustChange: false, cancellationToken);
        if (set.IsFailure)
        {
            return set.Error;
        }

        store.Add(new SecurityEvent(SecurityEventKind.PasswordChanged, user.Id, user.UserName, null, ip, null, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<Result<MeDto>> MeAsync(CancellationToken cancellationToken)
    {
        var modules = registry.Enabled.Select(m => new ModuleEntitlementDto(m.Code, m.Name)).ToList();
        if (await CurrentAsync(cancellationToken) is not { } user)
        {
            // Dev user or an external principal without a local user: report the token's view only.
            var name = currentUser.UserName ?? string.Empty;
            return new MeDto(name, null, null, false, registry.Permissions.Where(currentUser.HasPermission).Order().ToList(), modules, currentUser.OrgUnits?.ToList(), options.CurrentValue.Branches);
        }

        var credential = await store.GetCredentialAsync(user.Id, cancellationToken);
        var mustChange = credential?.MustChangePassword ?? false;
        var granted = mustChange ? [] : await permissions.ForUserAsync(user, cancellationToken);
        return new MeDto(user.UserName, user.DisplayName, user.Email, mustChange, granted.ToList(), modules, await permissions.OrgScopeAsync(user.Id, cancellationToken),
            options.CurrentValue.Branches);
    }

    /// <summary>First administrator, once: no users yet and the right Iam:BootstrapToken. Creates role ADMIN ("*").</summary>
    public async Task<Result<UserDto>> BootstrapAsync(BootstrapRequest r, string? ip, CancellationToken cancellationToken)
    {
        var expected = options.CurrentValue.BootstrapToken;
        if (string.IsNullOrEmpty(expected) || r.SetupToken is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(r.SetupToken), Encoding.UTF8.GetBytes(expected))
            || await store.AnyUsersAsync(cancellationToken))
        {
            return IdentityErrors.BootstrapClosed;
        }

        using var system = SystemActor.Begin("system:bootstrap");
        return await unitOfWork.InTransactionAsync<UserDto>(async ct =>
        {
            var now = clock.UtcNow;
            var role = Role.Create("ADMIN", "Administrator", [Role.AllPermissions]).Value;
            role.AutoApprove("system:bootstrap", "First administrator role (set-up)", now);
            role.ApplyIfApproved(now);
            store.Add(role);

            var created = AppUser.Create(r.UserName, r.Email, r.DisplayName, [role.Id]);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var user = created.Value;
            if (PasswordProblem(r.Password, user.UserName) is { } weak)
            {
                return weak;
            }

            user.AutoApprove("system:bootstrap", "First administrator (set-up)", now);
            user.ApplyIfApproved(now);
            store.Add(user);
            var hash = hasher.Hash(r.Password);
            store.Add(new UserCredential(user.Id, hash, mustChange: false, now));
            store.Add(new PasswordHistoryEntry(user.Id, hash, now));
            store.Add(new SecurityEvent(SecurityEventKind.Bootstrap, user.Id, user.UserName, "system:bootstrap", ip, null, now));
            if (!await unitOfWork.TrySaveChangesAsync(ct))
            {
                return IdentityErrors.BootstrapClosed; // a parallel set-up won
            }

            return user.ToDto(null, new Dictionary<Guid, string> { [role.Id] = role.Code });
        }, cancellationToken);
    }

    /// <summary>Checks length, letters + digits, no user name inside, and the last Iam:PasswordHistory passwords.</summary>
    internal async Task<Result> SetPasswordAsync(AppUser user, UserCredential credential, string? password, bool mustChange, CancellationToken cancellationToken)
    {
        if (PasswordProblem(password, user.UserName) is { } weak)
        {
            return weak;
        }

        var history = options.CurrentValue.PasswordHistory;
        var recent = await store.RecentPasswordHashesAsync(user.Id, history, cancellationToken);
        if (hasher.Verify(credential.PasswordHash, password!).Ok || recent.Any(h => hasher.Verify(h, password!).Ok))
        {
            return IdentityErrors.PasswordReused(history);
        }

        var now = clock.UtcNow;
        var hash = hasher.Hash(password!);
        credential.SetPassword(hash, mustChange, now);
        store.Add(new PasswordHistoryEntry(user.Id, hash, now));
        foreach (var t in await store.ActiveRefreshTokensAsync(user.Id, null, cancellationToken))
        {
            t.Revoke("Password changed", now);
        }

        return Result.Success();
    }

    internal Error? PasswordProblem(string? password, string userName)
    {
        var o = options.CurrentValue;
        var min = Math.Max(8, o.PasswordMinLength);
        var weak = password is null || password.Length < min || password.Length > 128 || password.Contains(userName, StringComparison.OrdinalIgnoreCase)
            || (o.PasswordRequireLetter && !password.Any(char.IsLetter)) || (o.PasswordRequireDigit && !password.Any(char.IsDigit))
            || (o.PasswordRequireUppercase && !password.Any(char.IsUpper)) || (o.PasswordRequireLowercase && !password.Any(char.IsLower))
            || (o.PasswordRequireSymbol && password.All(char.IsLetterOrDigit));
        return weak ? IdentityErrors.PasswordWeak(PasswordRules(o, min)) : null;
    }

    private static string PasswordRules(IamOptions o, int min)
    {
        var needs = new List<string> { $"at least {min} characters" };
        if (o.PasswordRequireLetter) needs.Add("a letter");
        if (o.PasswordRequireUppercase) needs.Add("an upper-case letter");
        if (o.PasswordRequireLowercase) needs.Add("a lower-case letter");
        if (o.PasswordRequireDigit) needs.Add("a digit");
        if (o.PasswordRequireSymbol) needs.Add("a symbol");
        return string.Join(", ", needs);
    }

    internal string HashPassword(string password) => hasher.Hash(password);

    internal static string HashToken(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));

    private async Task<AppUser?> CurrentAsync(CancellationToken cancellationToken) =>
        currentUser.UserName is { } name ? await store.FindUserAsync(name.ToLowerInvariant(), cancellationToken) : null;

    private async Task<Result<TokenResponse>> IssueAsync(AppUser user, UserCredential credential, Guid familyId, string? ip, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var o = options.CurrentValue;
        var granted = credential.MustChangePassword ? [] : await permissions.ForUserAsync(user, cancellationToken);
        var (access, expires) = issuer.Issue(user, granted, await permissions.OrgScopeAsync(user.Id, cancellationToken), credential.MustChangePassword, now);
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var refreshExpires = now.AddDays(o.RefreshTokenDays);
        store.Add(new RefreshToken(user.Id, familyId, HashToken(refresh), now, refreshExpires, ip));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new TokenResponse(access, expires, refresh, refreshExpires, "Bearer", credential.MustChangePassword);
    }
}
