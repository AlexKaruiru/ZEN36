using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Api.Controllers;

public abstract class IdentityControllerBase : ApiControllerBase
{
    protected string? Ip => HttpContext?.Connection.RemoteIpAddress?.ToString();

    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);

    protected ActionResult NoContentOr(Result<bool> result) => result.IsSuccess ? NoContent() : ToProblem(result.Error);
}

[Route("iam/auth")]
public sealed class AuthController(IAuthService auth) : IdentityControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        Respond(await auth.LoginAsync(request, Ip, cancellationToken));

    /// <summary>Swap a refresh token for a new pair (the old one stops working; using it again ends the session family).</summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<TokenResponse>> Refresh(RefreshRequest request, CancellationToken cancellationToken) =>
        Respond(await auth.RefreshAsync(request, Ip, cancellationToken));

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<ActionResult> Logout(RefreshRequest request, CancellationToken cancellationToken) => NoContentOr(await auth.LogoutAsync(request, Ip, cancellationToken));

    /// <summary>Allowed with a password-change-only token. Ends every session: sign in again with the new password.</summary>
    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        NoContentOr(await auth.ChangePasswordAsync(request, Ip, cancellationToken));
}

[Route("iam")]
public sealed class MeController(IAuthService auth, IUserAdminService admin) : IdentityControllerBase
{
    /// <summary>The signed-in user, their permissions and the switched-on modules (menus and routes for the frontend).</summary>
    [HttpGet("me")]
    public async Task<ActionResult<MeDto>> Me(CancellationToken cancellationToken) => Respond(await auth.MeAsync(cancellationToken));

    /// <summary>First administrator, once (no users yet, Iam:BootstrapToken must match).</summary>
    [AllowAnonymous]
    [HttpPost("bootstrap")]
    public async Task<ActionResult<UserDto>> Bootstrap(BootstrapRequest request, CancellationToken cancellationToken) =>
        Created(await auth.BootstrapAsync(request, Ip, cancellationToken));

    [RequirePermission("core.roles.view")]
    [HttpGet("permissions")]
    public ActionResult<IReadOnlyList<PermissionDto>> Permissions() => Ok(admin.Permissions());

    [RequirePermission("core.security.view")]
    [HttpGet("security-events")]
    public async Task<ActionResult<IReadOnlyList<SecurityEventDto>>> SecurityEvents(
        [FromQuery] Guid? userId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] int? take, CancellationToken cancellationToken) =>
        Ok(await admin.SecurityEventsAsync(userId, from, to, take, cancellationToken));
}

[Route("iam/users")]
public sealed class UsersController(IUserAdminService admin) : IdentityControllerBase
{
    [RequirePermission("core.users.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> List(CancellationToken cancellationToken) => Ok(await admin.ListUsersAsync(cancellationToken));

    [RequirePermission("core.users.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await admin.GetUserAsync(id, cancellationToken));

    /// <summary>The user must change the initial password at first sign-in; signing in waits for approval (policy core.user).</summary>
    [RequirePermission("core.users.manage")]
    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken cancellationToken) =>
        Created(await admin.CreateUserAsync(request, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/roles")]
    public async Task<ActionResult<UserDto>> Roles(Guid id, SetRolesRequest request, CancellationToken cancellationToken) =>
        Respond(await admin.SetUserRolesAsync(id, request, cancellationToken));

    [RequirePermission("core.users.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<UserDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await admin.ApproveUserAsync(id, request, cancellationToken));

    [RequirePermission("core.users.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<UserDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await admin.RejectUserAsync(id, request, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/lock")]
    public async Task<ActionResult<UserDto>> Lock(Guid id, ReasonRequest request, CancellationToken cancellationToken) =>
        Respond(await admin.LockUserAsync(id, request, Ip, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/unlock")]
    public async Task<ActionResult<UserDto>> Unlock(Guid id, CancellationToken cancellationToken) => Respond(await admin.UnlockUserAsync(id, Ip, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/disable")]
    public async Task<ActionResult<UserDto>> Disable(Guid id, CancellationToken cancellationToken) =>
        Respond(await admin.SetUserDisabledAsync(id, true, Ip, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/enable")]
    public async Task<ActionResult<UserDto>> Enable(Guid id, CancellationToken cancellationToken) =>
        Respond(await admin.SetUserDisabledAsync(id, false, Ip, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<UserDto>> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken cancellationToken) =>
        Respond(await admin.ResetPasswordAsync(id, request, Ip, cancellationToken));

    [RequirePermission("core.users.manage")]
    [HttpPost("{id:guid}/revoke-sessions")]
    public async Task<ActionResult<UserDto>> RevokeSessions(Guid id, CancellationToken cancellationToken) =>
        Respond(await admin.RevokeSessionsAsync(id, Ip, cancellationToken));

    /// <summary>Super users / service accounts: password never expires. Needs the approve right; never on yourself.</summary>
    [RequirePermission("core.users.approve")]
    [HttpPost("{id:guid}/password-never-expires")]
    public async Task<ActionResult<UserDto>> PasswordNeverExpires(Guid id, PasswordNeverExpiresRequest request, CancellationToken cancellationToken) =>
        Respond(await admin.SetPasswordNeverExpiresAsync(id, request.NeverExpires, Ip, cancellationToken));
}

[Route("iam/roles")]
public sealed class RolesController(IUserAdminService admin) : IdentityControllerBase
{
    [RequirePermission("core.roles.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> List(CancellationToken cancellationToken) => Ok(await admin.ListRolesAsync(cancellationToken));

    [RequirePermission("core.roles.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RoleDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await admin.GetRoleAsync(id, cancellationToken));

    [RequirePermission("core.roles.manage")]
    [HttpPost]
    public async Task<ActionResult<RoleDto>> Create(CreateRoleRequest request, CancellationToken cancellationToken) =>
        Created(await admin.CreateRoleAsync(request, cancellationToken));

    [RequirePermission("core.roles.manage")]
    [HttpPost("{id:guid}/permissions")]
    public async Task<ActionResult<RoleDto>> SetPermissions(Guid id, SetPermissionsRequest request, CancellationToken cancellationToken) =>
        Respond(await admin.SetRolePermissionsAsync(id, request, cancellationToken));

    [RequirePermission("core.roles.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<RoleDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await admin.ApproveRoleAsync(id, request, cancellationToken));

    [RequirePermission("core.roles.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RoleDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await admin.RejectRoleAsync(id, request, cancellationToken));
}
