using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Services;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <summary>What the client may change without touching the settings file. A change applies at once when approved, without a restart.</summary>
[Route("iam/settings")]
public sealed class SettingsController(SettingsService settings) : IdentityControllerBase
{
    [RequirePermission("core.settings.view", "core.settings.edit", "core.settings.approve")]
    [HttpGet]
    public async Task<ActionResult<SettingsDto>> Get(CancellationToken cancellationToken) => Ok(await settings.GetAsync(cancellationToken));

    [RequirePermission("core.settings.edit")]
    [HttpPut]
    public async Task<ActionResult<SettingsDto>> Change(ChangeSettingsRequest request, CancellationToken cancellationToken) =>
        Respond(await settings.ChangeAsync(request, cancellationToken));

    [RequirePermission("core.settings.view", "core.settings.edit", "core.settings.approve")]
    [HttpGet("changes")]
    public async Task<ActionResult<IReadOnlyList<SettingChangeDto>>> Changes([FromQuery] string? key, CancellationToken cancellationToken) =>
        Ok(await settings.HistoryAsync(key, cancellationToken));

    [RequirePermission("core.settings.approve")]
    [HttpPost("changes/{id:guid}/approve")]
    public async Task<ActionResult<SettingChangeDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await settings.DecideAsync(id, approve: true, request?.Remarks, cancellationToken));

    [RequirePermission("core.settings.approve")]
    [HttpPost("changes/{id:guid}/reject")]
    public async Task<ActionResult<SettingChangeDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await settings.DecideAsync(id, approve: false, request?.Remarks, cancellationToken));
}
