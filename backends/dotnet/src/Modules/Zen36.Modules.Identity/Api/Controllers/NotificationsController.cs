using Microsoft.AspNetCore.Mvc;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <summary>The signed-in user's own notifications; being signed in is enough.</summary>
[Route("iam/notifications")]
public sealed class NotificationsController(NotificationService notifications) : IdentityControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> List([FromQuery] bool unread, [FromQuery] int? take, CancellationToken cancellationToken) =>
        Ok(await notifications.ListAsync(unread, take, cancellationToken));

    [HttpGet("count")]
    public async Task<ActionResult<NotificationCountDto>> Count(CancellationToken cancellationToken) => Ok(await notifications.CountAsync(cancellationToken));

    [HttpPost("read")]
    public async Task<ActionResult<NotificationCountDto>> MarkRead(MarkReadRequest request, CancellationToken cancellationToken) =>
        Ok(await notifications.MarkReadAsync(request.Ids, cancellationToken));

    [HttpGet("preferences")]
    public async Task<ActionResult<NotificationPreferencesDto>> Preferences(CancellationToken cancellationToken) => Ok(await notifications.PreferencesAsync(cancellationToken));

    [HttpPut("preferences")]
    public async Task<ActionResult<NotificationPreferencesDto>> SetPreferences(NotificationPreferencesRequest request, CancellationToken cancellationToken) =>
        Respond(await notifications.SetPreferencesAsync(request, cancellationToken));
}
