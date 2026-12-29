using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Application.Dtos;

public sealed record LoginRequest(string UserName, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

/// <summary>MustChangePassword: the access token carries no permissions until the password is changed.</summary>
public sealed record TokenResponse(
    string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt, string TokenType, bool MustChangePassword);

public sealed record BootstrapRequest(string SetupToken, string UserName, string Email, string DisplayName, string Password);

public sealed record ModuleEntitlementDto(string Code, string Name);

/// <summary>What the frontend needs after sign-in: who, which permissions, which modules are switched on.</summary>
public sealed record MeDto(string UserName, string? DisplayName, string? Email, bool MustChangePassword, IReadOnlyList<string> Permissions, IReadOnlyList<ModuleEntitlementDto> Modules, IReadOnlyList<string>? OrgUnits, bool Branches);

public sealed record CreateUserRequest(string UserName, string Email, string DisplayName, IReadOnlyList<string> RoleCodes, string InitialPassword);

public sealed record SetRolesRequest(IReadOnlyList<string> RoleCodes);

public sealed record ApprovalDecisionRequest(string? Remarks);

public sealed record ReasonRequest(string Reason);

public sealed record ResetPasswordRequest(string TemporaryPassword);

public sealed record PasswordNeverExpiresRequest(bool NeverExpires);

public sealed record UserDto(
    Guid Id, string UserName, string Email, string DisplayName, bool IsDisabled, bool IsLocked, string? LockReason, bool PasswordNeverExpires, DateTimeOffset? LastLoginAt,
    DateTimeOffset? ActivatedAt, IReadOnlyList<string> Roles, IReadOnlyList<string> ProposedRoles, ApprovalStatus Status, string CreatedBy,
    string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

public sealed record CreateConnectedAppRequest(string Code, string Name, string? Contact, string RoleCode, int RequestsPerMinute, IReadOnlyList<string>? AllowedAddresses);

public sealed record ChangeConnectedAppRequest(string Name, string? Contact, int RequestsPerMinute, IReadOnlyList<string>? AllowedAddresses);

public sealed record SetConnectedAppActiveRequest(bool IsActive);

public sealed record CreateAppKeyRequest(int ValidDays);

public sealed record AppKeyDto(
    Guid Id, string Prefix, string CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, string? RevokedBy, DateTimeOffset? RevokedAt,
    DateTimeOffset? LastUsedAt, string? LastAddress, bool Works);

public sealed record ConnectedAppDto(
    Guid Id, string Code, string Name, string? Contact, string SignsAs, string RoleCode, string RoleName, IReadOnlyList<string> Permissions,
    IReadOnlyList<string> PermissionsLeftOut, int RequestsPerMinute, IReadOnlyList<string> AllowedAddresses, bool IsActive, IReadOnlyList<AppKeyDto> Keys,
    ApprovalStatus Status, string CreatedBy, DateTimeOffset CreatedAt, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

public sealed record NewAppKeyDto(string Key, ConnectedAppDto App);

public sealed record CreateRoleRequest(string Code, string Name, IReadOnlyList<string> Permissions);

public sealed record SetPermissionsRequest(IReadOnlyList<string> Permissions);

public sealed record RoleDto(
    Guid Id, string Code, string Name, DateTimeOffset? ActivatedAt, IReadOnlyList<string> Permissions, IReadOnlyList<string> ProposedPermissions,
    ApprovalStatus Status, string CreatedBy, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string? ChangedBy);

public sealed record PermissionDto(string Module, string Permission);

public sealed record SecurityEventDto(SecurityEventKind Kind, Guid? UserId, string UserName, string? Actor, string? Ip, string? Detail, DateTimeOffset At);

internal static class IdentityMappings
{
    public static UserDto ToDto(this AppUser u, UserCredential? c, IReadOnlyDictionary<Guid, string> roleCodes) => new(
        u.Id, u.UserName, u.Email, u.DisplayName, u.IsDisabled, c?.IsLocked ?? false, c?.LockReason, c?.PasswordNeverExpires ?? false, c?.LastLoginAt, u.ActivatedAt,
        u.ActiveRoleIds.Select(id => roleCodes.GetValueOrDefault(id, id.ToString())).Order().ToList(),
        u.ProposedRoleIds.Select(id => roleCodes.GetValueOrDefault(id, id.ToString())).Order().ToList(),
        u.Status, u.CreatedBy, u.VerifiedBy, u.VerifiedAt, u.VerifierRemarks, u.Maker);

    public static RoleDto ToDto(this Role r) => new(
        r.Id, r.Code, r.Name, r.ActivatedAt, r.ActivePermissions.Order().ToList(), r.ProposedPermissions.Order().ToList(), r.Status, r.CreatedBy, r.VerifiedBy,
        r.VerifiedAt, r.VerifierRemarks, r.Maker);

    public static SecurityEventDto ToDto(this SecurityEvent e) => new(e.Kind, e.UserId, e.UserName, e.Actor, e.Ip, e.Detail, e.At);
}
