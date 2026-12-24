using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Zen36.SharedKernel;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// The signed-in user, read from the authenticated principal (a ZEN36 token, an external OIDC token, or in Development the
/// dev user, see <see cref="Zen36Authentication"/>). Inside <see cref="SystemActor.Begin"/> the system actor is the user.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string PermissionClaim = "permission";

    /// <summary>One claim per organisation unit the user may see; none = every unit.</summary>
    public const string OrgUnitClaim = "org_unit";

    /// <summary>Development only: act as another user to try maker-checker (ignored in every other environment).</summary>
    public const string DevUserHeader = "X-Dev-User";

    public string? UserName
    {
        get
        {
            if (SystemActor.Current is { } system)
            {
                return system;
            }

            var principal = accessor.HttpContext?.User;
            return principal?.Identity?.IsAuthenticated == true
                ? principal.Identity.Name ?? principal.FindFirstValue("preferred_username") ?? principal.FindFirstValue("sub")
                : null;
        }
    }

    public bool HasPermission(string permission) =>
        SystemActor.Current is not null || accessor.HttpContext?.User.HasClaim(PermissionClaim, permission) == true;

    public IReadOnlyCollection<string>? OrgUnits =>
        SystemActor.Current is not null ? SystemActor.OrgUnits
        : accessor.HttpContext?.User.FindAll(OrgUnitClaim).Select(c => c.Value).ToList() is { Count: > 0 } units ? units : null;

    public bool IsSupervisedIn(string module) =>
        SystemActor.Current is null && accessor.HttpContext?.User.HasClaim(PermissionClaim, Zen36.SharedKernel.Auditing.Supervision.For(module)) == true;
}
