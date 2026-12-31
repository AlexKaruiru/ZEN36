using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;

namespace Zen36.Modules.Procurement.Api.Controllers;

/// <summary>The files of goods from abroad. They book nothing.</summary>
[Route("proc/shipments")]
public sealed class ShipmentsController(IShipmentService shipments) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShipmentSummaryDto>>> List(CancellationToken cancellationToken) =>
        Ok(await shipments.ListAsync(cancellationToken));

    [RequirePermission("proc.orders.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShipmentDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await shipments.GetAsync(id, cancellationToken));

    [RequirePermission("proc.orders.edit")]
    [HttpPost]
    public async Task<ActionResult<ShipmentDto>> Create(SaveShipmentRequest request, CancellationToken cancellationToken)
    {
        var result = await shipments.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("proc.orders.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ShipmentDto>> Change(Guid id, SaveShipmentRequest request, CancellationToken cancellationToken) =>
        Respond(await shipments.ChangeAsync(id, request, cancellationToken));

    [RequirePermission("proc.orders.edit")]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<ShipmentDto>> Close(Guid id, CancellationToken cancellationToken) =>
        Respond(await shipments.CloseAsync(id, cancellationToken));

    [RequirePermission("proc.orders.edit")]
    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<ShipmentDto>> Reopen(Guid id, CancellationToken cancellationToken) =>
        Respond(await shipments.ReopenAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
