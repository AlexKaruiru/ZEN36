using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;

namespace Zen36.Modules.FixedAssets.Api.Controllers;

[Route("fa/depreciation-runs")]
public sealed class DepreciationRunsController(IDepreciationService depreciation) : ApiControllerBase
{
    [RequirePermission("fa.assets.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DepreciationRunDto>>> List(CancellationToken cancellationToken) =>
        Ok(await depreciation.ListAsync(cancellationToken));

    [RequirePermission("fa.assets.view")]

    [HttpGet("preview")]
    public async Task<ActionResult<DepreciationRunDto>> Preview([FromQuery] DateOnly? month, CancellationToken cancellationToken) =>
        Respond(await depreciation.PreviewAsync(month, cancellationToken));

    [RequirePermission("fa.assets.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DepreciationRunDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await depreciation.GetAsync(id, cancellationToken));

    [RequirePermission("fa.depreciation.run")]

    [HttpPost]
    public async Task<ActionResult<DepreciationRunDto>> Create(CreateDepreciationRunRequest request, CancellationToken cancellationToken)
    {
        var result = await depreciation.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fa.depreciation.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<DepreciationRunDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await depreciation.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fa.depreciation.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<DepreciationRunDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await depreciation.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved record to the ledger (after fixing why it was refused).</summary>
    [RequirePermission("fa.depreciation.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<DepreciationRunDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await depreciation.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
