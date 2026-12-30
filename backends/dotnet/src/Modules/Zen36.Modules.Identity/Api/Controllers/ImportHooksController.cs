using System.Text;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Services;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <summary>Webhooks of a connected app: which list, which fields, what came in.</summary>
[Route("iam/apps/{id:guid}/hooks")]
public sealed class ImportHooksController(ImportHookService hooks) : IdentityControllerBase
{
    [RequirePermission("core.apps.view")]
    [HttpGet("/api/v1/iam/import-targets")]
    public ActionResult<IReadOnlyList<ImportTargetDto>> Targets() => Ok(hooks.Targets());

    [RequirePermission("core.apps.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ImportHookDto>>> List(Guid id, CancellationToken cancellationToken) => Respond(await hooks.ListAsync(id, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost]
    public async Task<ActionResult<ImportHookDto>> Create(Guid id, SaveImportHookRequest request, CancellationToken cancellationToken) =>
        Created(await hooks.CreateAsync(id, request, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPut("{hookId:guid}")]
    public async Task<ActionResult<ImportHookDto>> Change(Guid id, Guid hookId, SaveImportHookRequest request, CancellationToken cancellationToken) =>
        Respond(await hooks.ChangeAsync(id, hookId, request, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("try")]
    public async Task<ActionResult<ImportHookTrialDto>> Try(Guid id, TryImportHookRequest request, CancellationToken cancellationToken) =>
        Respond(await hooks.TryAsync(id, request, cancellationToken));

    [RequirePermission("core.apps.view")]
    [HttpGet("{hookId:guid}/deliveries")]
    public async Task<ActionResult<IReadOnlyList<ImportDeliveryDto>>> Deliveries(Guid id, Guid hookId, ImportDeliveryStatus? status, CancellationToken cancellationToken) =>
        Respond(await hooks.DeliveriesAsync(id, hookId, status, cancellationToken));

    [RequirePermission("core.apps.view")]
    [HttpGet("{hookId:guid}/deliveries/{deliveryId:guid}")]
    public async Task<ActionResult<ImportDeliveryDetailDto>> Delivery(Guid id, Guid hookId, Guid deliveryId, CancellationToken cancellationToken) =>
        Respond(await hooks.DeliveryAsync(id, hookId, deliveryId, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("{hookId:guid}/deliveries/{deliveryId:guid}/retry")]
    public async Task<ActionResult<ImportDeliveryDto>> Retry(Guid id, Guid hookId, Guid deliveryId, CancellationToken cancellationToken) =>
        Respond(await hooks.RetryAsync(id, hookId, deliveryId, cancellationToken));

    [RequirePermission("core.apps.manage")]
    [HttpPost("{hookId:guid}/deliveries/{deliveryId:guid}/dismiss")]
    public async Task<ActionResult<ImportDeliveryDto>> Dismiss(Guid id, Guid hookId, Guid deliveryId, CancellationToken cancellationToken) =>
        Respond(await hooks.DismissAsync(id, hookId, deliveryId, cancellationToken));
}

/// <summary>Where other systems send their records.</summary>
[Route("hooks")]
public sealed class HooksController(ImportHookService hooks) : IdentityControllerBase
{
    /// <summary>Only for the app the webhook belongs to; the service checks it, and the permission of the list.</summary>
    [HttpPost("{hookId:guid}")]
    [RequestSizeLimit(ImportDelivery.MaxBody)]
    public async Task<ActionResult<ImportDeliveryDto>> Receive(Guid hookId, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken cancellationToken)
    {
        // As it was sent: it is kept, and its hash tells whether it came before.
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        return Respond(await hooks.ReceiveAsync(hookId, await reader.ReadToEndAsync(cancellationToken), idempotencyKey, cancellationToken));
    }
}
