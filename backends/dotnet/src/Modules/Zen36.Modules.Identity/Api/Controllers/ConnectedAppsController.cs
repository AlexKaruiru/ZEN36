using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Services;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <summary>Outside systems that call this API with a key of their own (header X-Api-Key).</summary>
[Route("iam/apps")]
public sealed class ConnectedAppsController(ConnectedAppService apps) : IdentityControllerBase
{
    [RequirePermission("core.apps.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConnectedAppDto>>> List(CancellationToken cancellationToken) => Ok(await apps.ListAsync(cancellationToken));

    [RequirePermission("core.apps.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConnectedAppDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await apps.GetAsync(id, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost]
    public async Task<ActionResult<ConnectedAppDto>> Create(CreateConnectedAppRequest request, CancellationToken cancellationToken) =>
        Created(await apps.CreateAsync(request, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ConnectedAppDto>> Change(Guid id, ChangeConnectedAppRequest request, CancellationToken cancellationToken) =>
        Respond(await apps.ChangeAsync(id, request, cancellationToken));

    [RequirePermission("core.apps.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ConnectedAppDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await apps.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("core.apps.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ConnectedAppDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await apps.RejectAsync(id, request, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("{id:guid}/active")]
    public async Task<ActionResult<ConnectedAppDto>> SetActive(Guid id, SetConnectedAppActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await apps.SetActiveAsync(id, request.IsActive, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("{id:guid}/keys")]
    public async Task<ActionResult<NewAppKeyDto>> CreateKey(Guid id, CreateAppKeyRequest request, CancellationToken cancellationToken) =>
        Created(await apps.CreateKeyAsync(id, request.ValidDays, Ip, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("{id:guid}/keys/{keyId:guid}/revoke")]
    public async Task<ActionResult<ConnectedAppDto>> RevokeKey(Guid id, Guid keyId, CancellationToken cancellationToken) =>
        Respond(await apps.RevokeKeyAsync(id, keyId, Ip, cancellationToken));
}
