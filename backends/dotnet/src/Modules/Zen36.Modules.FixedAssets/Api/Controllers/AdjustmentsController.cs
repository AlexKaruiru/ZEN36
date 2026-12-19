using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;

namespace Zen36.Modules.FixedAssets.Api.Controllers;

[Route("fa/adjustments")]
public sealed class AdjustmentsController(IAdjustmentService adjustments) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AdjustmentDto>>> List([FromQuery] Guid? assetId, CancellationToken cancellationToken) =>
        Ok(await adjustments.ListAsync(assetId, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdjustmentDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await adjustments.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<AdjustmentDto>> Create(CreateAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var result = await adjustments.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<AdjustmentDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await adjustments.ApproveAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<AdjustmentDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await adjustments.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved record to the ledger (after fixing why it was refused).</summary>
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<AdjustmentDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await adjustments.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
