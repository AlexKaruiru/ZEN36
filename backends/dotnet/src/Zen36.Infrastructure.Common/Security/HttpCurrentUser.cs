using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Zen36.SharedKernel;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// Reads the signed-in user from the request's claims. Authentication itself is still an open decision
/// (plan.md §14); until it exists, Development falls back to "Auth:DevUserName" so the app can be tried.
/// Outside Development an anonymous request has no user, and audited saves fail.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor, IHostEnvironment environment, IConfiguration configuration) : ICurrentUser
{
    public const string PermissionClaim = "permission";

    public string? UserName
    {
        get
        {
            var principal = accessor.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated == true)
            {
                return principal.FindFirstValue(ClaimTypes.Name) ?? principal.FindFirstValue("sub");
            }

            if (!environment.IsDevelopment())
            {
                return null;
            }

            // Development only: act as another user to try maker-checker (header ignored in every other environment).
            var devUser = accessor.HttpContext?.Request.Headers[DevUserHeader].ToString().Trim();
            return string.IsNullOrEmpty(devUser) ? configuration["Auth:DevUserName"] : devUser[..Math.Min(devUser.Length, 100)];
        }
    }

    public const string DevUserHeader = "X-Dev-User";

    public bool HasPermission(string permission) =>
        accessor.HttpContext?.User.HasClaim(PermissionClaim, permission) == true;
}
