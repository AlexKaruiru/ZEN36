using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;

namespace Zen36.Modules.Procurement.Api.Controllers;

[Route("proc/landed-costs")]
public sealed class LandedCostsController(ILandedCostService landedCosts) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LandedCostDto>>> List(CancellationToken cancellationToken) =>
        Ok(await landedCosts.ListAsync(cancellationToken));

    [RequirePermission("proc.orders.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LandedCostDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await landedCosts.GetAsync(id, cancellationToken));

    [RequirePermission("proc.receipts.edit")]
    [HttpPost]
    public async Task<ActionResult<LandedCostDto>> Create(CreateLandedCostRequest request, CancellationToken cancellationToken)
    {
        var result = await landedCosts.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>What each item would cost. Saves nothing.</summary>
    [RequirePermission("proc.receipts.edit")]
    [HttpPost("preview")]
    public async Task<ActionResult<IReadOnlyList<LandedCostItemDto>>> Preview(CreateLandedCostRequest request, CancellationToken cancellationToken) =>
        Respond(await landedCosts.PreviewAsync(request, cancellationToken));

    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<LandedCostDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await landedCosts.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<LandedCostDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await landedCosts.RejectAsync(id, request, cancellationToken));

    /// <summary>Books an approved landed cost again (after fixing why it was refused).</summary>
    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<LandedCostDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await landedCosts.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
