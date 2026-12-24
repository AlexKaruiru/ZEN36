using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Interfaces;

public interface IIdentityRepository
{
    Task<bool> AnyUsersAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<AppUser>> ListUsersAsync(CancellationToken cancellationToken);

    Task<AppUser?> GetUserAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>By user name or e-mail (both stored lower-case).</summary>
    Task<AppUser?> FindUserAsync(string userNameOrEmail, CancellationToken cancellationToken);

    void Add(AppUser user);

    Task<IReadOnlyList<Role>> ListRolesAsync(CancellationToken cancellationToken);

    Task<Role?> GetRoleAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> FindRolesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    Task<IReadOnlyList<Role>> GetRolesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    void Add(Role role);

    /// <summary>Tracked.</summary>
    Task<UserCredential?> GetCredentialAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserCredential>> GetCredentialsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    void Add(UserCredential credential);

    Task<IReadOnlyList<string>> RecentPasswordHashesAsync(Guid userId, int count, CancellationToken cancellationToken);

    void Add(PasswordHistoryEntry entry);

    /// <summary>Tracked.</summary>
    Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Tracked; active tokens only.</summary>
    Task<IReadOnlyList<RefreshToken>> ActiveRefreshTokensAsync(Guid userId, Guid? familyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(CancellationToken cancellationToken);

    Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken cancellationToken);

    void Add(OrgUnit unit);

    /// <summary>Tracked.</summary>
    Task<CompanyDetails?> GetCompanyDetailsAsync(CancellationToken cancellationToken);

    void Add(CompanyDetails details);

    Task<IReadOnlyList<UserOrgScope>> GetScopeRowsAsync(Guid userId, CancellationToken cancellationToken);

    void Add(UserOrgScope row);

    void Remove(UserOrgScope row);

    /// <summary>When the session (refresh-token family) began: its first token.</summary>
    Task<DateTimeOffset?> FamilyStartedAtAsync(Guid familyId, CancellationToken cancellationToken);

    void Add(RefreshToken token);

    void Add(SecurityEvent securityEvent);

    Task<IReadOnlyList<SecurityEvent>> ListSecurityEventsAsync(Guid? userId, DateTimeOffset? from, DateTimeOffset? to, int take, CancellationToken cancellationToken);
}

public interface IIdentityUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (user name, e-mail, role code).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface IPasswordHasher
{
    string Hash(string password);

    /// <returns>Ok: the password matches. NeedsRehash: it matches but was hashed with a lower cost.</returns>
    (bool Ok, bool NeedsRehash) Verify(string hash, string password);
}

/// <summary>Signs access tokens (RS256, see Infrastructure.Common TokenSigningKey).</summary>
public interface IAccessTokenIssuer
{
    /// <summary><paramref name="orgUnits"/>: units the user may see (sub-units included); null = every unit.</summary>
    (string Token, DateTimeOffset ExpiresAt) Issue(AppUser user, IReadOnlyCollection<string> permissions, IReadOnlyCollection<string>? orgUnits, bool mustChangePassword, DateTimeOffset now);
}

public interface IAuthService
{
    Task<Result<TokenResponse>> LoginAsync(LoginRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<TokenResponse>> RefreshAsync(RefreshRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<bool>> LogoutAsync(RefreshRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<bool>> ChangePasswordAsync(ChangePasswordRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<MeDto>> MeAsync(CancellationToken cancellationToken);

    Task<Result<UserDto>> BootstrapAsync(BootstrapRequest request, string? ip, CancellationToken cancellationToken);
}

public interface IUserAdminService
{
    Task<IReadOnlyList<UserDto>> ListUsersAsync(CancellationToken cancellationToken);

    Task<Result<UserDto>> GetUserAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<UserDto>> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<Result<UserDto>> SetUserRolesAsync(Guid id, SetRolesRequest request, CancellationToken cancellationToken);

    Task<Result<UserDto>> ApproveUserAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<UserDto>> RejectUserAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<UserDto>> LockUserAsync(Guid id, ReasonRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<UserDto>> UnlockUserAsync(Guid id, string? ip, CancellationToken cancellationToken);

    Task<Result<UserDto>> SetUserDisabledAsync(Guid id, bool disabled, string? ip, CancellationToken cancellationToken);

    Task<Result<UserDto>> ResetPasswordAsync(Guid id, ResetPasswordRequest request, string? ip, CancellationToken cancellationToken);

    Task<Result<UserDto>> RevokeSessionsAsync(Guid id, string? ip, CancellationToken cancellationToken);

    Task<Result<UserDto>> SetPasswordNeverExpiresAsync(Guid id, bool neverExpires, string? ip, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken cancellationToken);

    Task<Result<RoleDto>> GetRoleAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<RoleDto>> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken);

    Task<Result<RoleDto>> SetRolePermissionsAsync(Guid id, SetPermissionsRequest request, CancellationToken cancellationToken);

    Task<Result<RoleDto>> ApproveRoleAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<RoleDto>> RejectRoleAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    IReadOnlyList<PermissionDto> Permissions();

    /// <summary>Newest first; <paramref name="from"/> counts, <paramref name="to"/> does not.</summary>
    Task<IReadOnlyList<SecurityEventDto>> SecurityEventsAsync(Guid? userId, DateTimeOffset? from, DateTimeOffset? to, int? take, CancellationToken cancellationToken);
}
