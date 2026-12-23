using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>
/// Users and roles. New users, role changes and permission changes are maker-checker (approval policy "core.user" and
/// "core.role"); the approved set stays in force until a change is approved. Lock, unlock, disable, password reset and
/// ending sessions take effect at once and are written to the security events.
/// </summary>
// Not yet: branch/department scope on users (row-level security), role expiry dates, bulk user import, SCIM provisioning.
public sealed class UserAdminService(
    IIdentityRepository store,
    IIdentityUnitOfWork unitOfWork,
    AuthService auth,
    PermissionResolver permissions,
    ModuleRegistry registry,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals) : IUserAdminService
{
    public async Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken cancellationToken)
    {
        var users = await store.ListUsersAsync(cancellationToken);
        var credentials = (await store.GetCredentialsAsync(users.Select(u => u.Id).ToList(), cancellationToken)).ToDictionary(c => c.Id);
        var codes = await RoleCodesAsync(cancellationToken);
        return users.Select(u => u.ToDto(credentials.GetValueOrDefault(u.Id), codes)).ToList();
    }

    public async Task<Result<UserDto>> GetUserAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetUserAsync(id, false, cancellationToken) is { } u ? await DtoAsync(u, cancellationToken) : IdentityErrors.UserNotFound(id);

    public Task<Result<UserDto>> CreateUserAsync(CreateUserRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<UserDto>(async ct =>
        {
            var roles = await RolesAsync(r.RoleCodes, ct);
            if (roles.IsFailure)
            {
                return roles.Error;
            }

            var created = AppUser.Create(r.UserName, r.Email, r.DisplayName, roles.Value);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var user = created.Value;
            if (await store.FindUserAsync(user.UserName, ct) is not null || await store.FindUserAsync(user.Email, ct) is not null)
            {
                return IdentityErrors.UserExists(user.UserName);
            }

            if (auth.PasswordProblem(r.InitialPassword, user.UserName) is { } weak)
            {
                return weak;
            }

            var now = clock.UtcNow;
            user.ApplyApprovalPolicy(approvals, AppUser.RecordType, currentUser, now);
            user.ApplyIfApproved(now);
            store.Add(user);
            var hash = auth.HashPassword(r.InitialPassword);
            store.Add(new UserCredential(user.Id, hash, mustChange: true, now));
            store.Add(new PasswordHistoryEntry(user.Id, hash, now));
            if (!await unitOfWork.TrySaveChangesAsync(ct))
            {
                return IdentityErrors.UserExists(user.UserName);
            }

            return await DtoAsync(user, ct);
        }, cancellationToken);

    public async Task<Result<UserDto>> SetUserRolesAsync(Guid id, SetRolesRequest request, CancellationToken cancellationToken)
    {
        var roles = await RolesAsync(request.RoleCodes, cancellationToken);
        return roles.IsFailure ? roles.Error : await WithUserAsync(id, u =>
        {
            var done = u.ProposeRoles(roles.Value);
            if (done.IsSuccess)
            {
                u.ApplyApprovalPolicy(approvals, AppUser.RecordType, currentUser, clock.UtcNow);
                u.ApplyIfApproved(clock.UtcNow);
            }

            return done;
        }, cancellationToken);
    }

    public Task<Result<UserDto>> ApproveUserAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithUserAsync(id, u =>
        {
            if (IsSelf(u))
            {
                return IdentityErrors.CannotApproveSelf;
            }

            var done = u.Approve(currentUser, request?.Remarks, clock.UtcNow);
            if (done.IsSuccess)
            {
                u.ApplyIfApproved(clock.UtcNow);
            }

            return done;
        }, cancellationToken);

    public Task<Result<UserDto>> RejectUserAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithUserAsync(id, u =>
        {
            if (IsSelf(u))
            {
                return IdentityErrors.CannotApproveSelf;
            }

            var done = u.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (done.IsSuccess)
            {
                u.DropProposal();
            }

            return done;
        }, cancellationToken);

    public Task<Result<UserDto>> LockUserAsync(Guid id, ReasonRequest request, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, async (user, credential, now, ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 200)
            {
                return IdentityErrors.TextInvalid;
            }

            credential.Lock(request.Reason.Trim(), now);
            await RevokeAllAsync(user.Id, "Account locked", now, ct);
            store.Add(new SecurityEvent(SecurityEventKind.Locked, user.Id, user.UserName, currentUser.UserName, ip, request.Reason.Trim(), now));
            return Result.Success();
        }, cancellationToken);

    public Task<Result<UserDto>> UnlockUserAsync(Guid id, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, (user, credential, now, _) =>
        {
            if (IsSelf(user))
            {
                return Task.FromResult<Result>(IdentityErrors.CannotApproveSelf);
            }

            credential.Unlock();
            store.Add(new SecurityEvent(SecurityEventKind.Unlocked, user.Id, user.UserName, currentUser.UserName, ip, null, now));
            return Task.FromResult(Result.Success());
        }, cancellationToken);

    public Task<Result<UserDto>> SetUserDisabledAsync(Guid id, bool disabled, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, async (user, _, now, ct) =>
        {
            if (!disabled && IsSelf(user))
            {
                return IdentityErrors.CannotApproveSelf;
            }

            user.SetDisabled(disabled);
            if (disabled)
            {
                await RevokeAllAsync(user.Id, "Account disabled", now, ct);
                store.Add(new SecurityEvent(SecurityEventKind.SessionsRevoked, user.Id, user.UserName, currentUser.UserName, ip, "Account disabled", now));
            }
            else
            {
                store.Add(new SecurityEvent(SecurityEventKind.Enabled, user.Id, user.UserName, currentUser.UserName, ip, null, now));
            }

            return Result.Success();
        }, cancellationToken);

    /// <summary>Administrator sets a temporary password; the user must change it at next sign-in. Ends the user's sessions.</summary>
    public Task<Result<UserDto>> ResetPasswordAsync(Guid id, ResetPasswordRequest request, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, async (user, credential, now, ct) =>
        {
            if (IsSelf(user))
            {
                return IdentityErrors.CannotApproveSelf; // use change-password for your own
            }

            var set = await auth.SetPasswordAsync(user, credential, request.TemporaryPassword, mustChange: true, ct);
            if (set.IsSuccess)
            {
                credential.Unlock();
                store.Add(new SecurityEvent(SecurityEventKind.PasswordReset, user.Id, user.UserName, currentUser.UserName, ip, null, now));
            }

            return set;
        }, cancellationToken);

    public Task<Result<UserDto>> RevokeSessionsAsync(Guid id, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, async (user, _, now, ct) =>
        {
            await RevokeAllAsync(user.Id, "Revoked by administrator", now, ct);
            store.Add(new SecurityEvent(SecurityEventKind.SessionsRevoked, user.Id, user.UserName, currentUser.UserName, ip, null, now));
            return Result.Success();
        }, cancellationToken);

    public Task<Result<UserDto>> SetPasswordNeverExpiresAsync(Guid id, bool neverExpires, string? ip, CancellationToken cancellationToken) =>
        WithCredentialAsync(id, (user, credential, now, _) =>
        {
            if (IsSelf(user))
            {
                return Task.FromResult<Result>(IdentityErrors.CannotApproveSelf);
            }

            credential.SetPasswordNeverExpires(neverExpires);
            store.Add(new SecurityEvent(SecurityEventKind.PasswordExpiryChanged, user.Id, user.UserName, currentUser.UserName, ip, neverExpires ? "Never expires" : "Expires", now));
            return Task.FromResult(Result.Success());
        }, cancellationToken);

    public async Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken cancellationToken) =>
        (await store.ListRolesAsync(cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<RoleDto>> GetRoleAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetRoleAsync(id, false, cancellationToken) is { } r ? r.ToDto() : IdentityErrors.RoleNotFound(id.ToString());

    public async Task<Result<RoleDto>> CreateRoleAsync(CreateRoleRequest r, CancellationToken cancellationToken)
    {
        if (CheckPermissions(r.Permissions) is { } bad)
        {
            return bad;
        }

        var created = Role.Create(r.Code, r.Name, r.Permissions);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var role = created.Value;
        if ((await store.FindRolesAsync([role.Code], cancellationToken)).Count > 0)
        {
            return IdentityErrors.RoleExists(role.Code);
        }

        var now = clock.UtcNow;
        role.ApplyApprovalPolicy(approvals, Role.RecordType, currentUser, now);
        role.ApplyIfApproved(now);
        store.Add(role);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? role.ToDto() : IdentityErrors.RoleExists(role.Code);
    }

    public Task<Result<RoleDto>> SetRolePermissionsAsync(Guid id, SetPermissionsRequest request, CancellationToken cancellationToken) =>
        CheckPermissions(request.Permissions) is { } bad
            ? Task.FromResult<Result<RoleDto>>(bad)
            : WithRoleAsync(id, r =>
            {
                var done = r.ProposePermissions(request.Permissions);
                r.ApplyApprovalPolicy(approvals, Role.RecordType, currentUser, clock.UtcNow);
                r.ApplyIfApproved(clock.UtcNow);
                return done;
            }, cancellationToken);

    public Task<Result<RoleDto>> ApproveRoleAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithRoleAsync(id, r =>
        {
            var done = r.Approve(currentUser, request?.Remarks, clock.UtcNow);
            if (done.IsSuccess)
            {
                r.ApplyIfApproved(clock.UtcNow);
            }

            return done;
        }, cancellationToken);

    public Task<Result<RoleDto>> RejectRoleAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithRoleAsync(id, r =>
        {
            var done = r.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (done.IsSuccess)
            {
                r.DropProposal();
            }

            return done;
        }, cancellationToken);

    /// <summary>Every permission a role can grant now: those of the switched-on modules.</summary>
    public IReadOnlyList<PermissionDto> Permissions() =>
        registry.Enabled.SelectMany(m => m.Permissions.Select(p => new PermissionDto(m.Code, p))).OrderBy(p => p.Permission, StringComparer.Ordinal).ToList();

    public async Task<IReadOnlyList<SecurityEventDto>> SecurityEventsAsync(
        Guid? userId, DateTimeOffset? from, DateTimeOffset? to, int? take, CancellationToken cancellationToken) =>
        (await store.ListSecurityEventsAsync(userId, from, to, Math.Clamp(take ?? 200, 1, 1000), cancellationToken)).Select(e => e.ToDto()).ToList();

    private bool IsSelf(AppUser user) => string.Equals(user.UserName, currentUser.UserName, StringComparison.OrdinalIgnoreCase);

    private Error? CheckPermissions(IReadOnlyList<string>? names)
    {
        if (names is null || names.Count == 0)
        {
            return IdentityErrors.PermissionsUnknown(["(none given)"]);
        }

        var unknown = permissions.Unknown(names);
        return unknown.Count > 0 ? IdentityErrors.PermissionsUnknown(unknown) : null;
    }

    private async Task<Result<IReadOnlyCollection<Guid>>> RolesAsync(IReadOnlyList<string>? codes, CancellationToken ct)
    {
        var wanted = (codes ?? []).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0).Distinct().ToList();
        if (wanted.Count == 0)
        {
            return IdentityErrors.NoRoles;
        }

        var found = await store.FindRolesAsync(wanted, ct);
        var missing = wanted.Except(found.Where(r => r.ActivatedAt is not null).Select(r => r.Code)).ToList();
        return missing.Count > 0 ? IdentityErrors.RoleNotFound(string.Join(", ", missing)) : found.Select(r => r.Id).ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, string>> RoleCodesAsync(CancellationToken ct) =>
        (await store.ListRolesAsync(ct)).ToDictionary(r => r.Id, r => r.Code);

    private async Task<UserDto> DtoAsync(AppUser user, CancellationToken ct) =>
        user.ToDto(await store.GetCredentialAsync(user.Id, ct), await RoleCodesAsync(ct));

    private async Task RevokeAllAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var t in await store.ActiveRefreshTokensAsync(userId, null, ct))
        {
            t.Revoke(reason, now);
        }
    }

    private Task<Result<UserDto>> WithUserAsync(Guid id, Func<AppUser, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<UserDto>(async ct =>
        {
            await unitOfWork.LockAsync<AppUser>([id], ct);
            if (await store.GetUserAsync(id, true, ct) is not { } user)
            {
                return IdentityErrors.UserNotFound(id);
            }

            var done = action(user);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return await DtoAsync(user, ct);
        }, cancellationToken);

    private Task<Result<UserDto>> WithCredentialAsync(
        Guid id, Func<AppUser, UserCredential, DateTimeOffset, CancellationToken, Task<Result>> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<UserDto>(async ct =>
        {
            await unitOfWork.LockAsync<AppUser>([id], ct);
            if (await store.GetUserAsync(id, true, ct) is not { } user || await store.GetCredentialAsync(id, ct) is not { } credential)
            {
                return IdentityErrors.UserNotFound(id);
            }

            var done = await action(user, credential, clock.UtcNow, ct);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return await DtoAsync(user, ct);
        }, cancellationToken);

    private Task<Result<RoleDto>> WithRoleAsync(Guid id, Func<Role, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<RoleDto>(async ct =>
        {
            await unitOfWork.LockAsync<Role>([id], ct);
            if (await store.GetRoleAsync(id, true, ct) is not { } role)
            {
                return IdentityErrors.RoleNotFound(id.ToString());
            }

            var done = action(role);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return role.ToDto();
        }, cancellationToken);
}
