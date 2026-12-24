using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Zen36.SharedKernel;

namespace Zen36.Infrastructure.Common.Security;

/// <summary>
/// 403 unless the signed-in user holds the permission (or, when more are given, any one of them). Signing in itself is enforced for every endpoint by the fallback
/// policy (see <see cref="Zen36Authentication"/>); mark public endpoints [AllowAnonymous].
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string permission, params string[] others) : Attribute, IAuthorizationFilter
{
    public string Permission { get; } = permission;

    public IReadOnlyList<string> Others { get; } = others;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (context.HttpContext.User.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
        }
        else if (!user.HasPermission(Permission) && !Others.Any(user.HasPermission))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden, Title = "Forbidden", Detail = $"You need the permission {string.Join(" or ", [Permission, .. Others])}.",
                Extensions = { ["code"] = "auth.permission_required" },
            }) { StatusCode = StatusCodes.Status403Forbidden };
        }
    }
}
