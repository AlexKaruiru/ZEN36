using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;

namespace Zen36.Modules.FixedAssets.Api.Controllers;

[Route("fa/assets")]
public sealed class AssetsController(IFixedAssetService assets) : ApiControllerBase
{
    /// <summary>The asset register (cost, accumulated depreciation, net book value).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AssetDto>>> List([FromQuery] string? category, [FromQuery] bool includeDisposed, CancellationToken cancellationToken) =>
        Ok(await assets.ListAsync(category, includeDisposed, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssetDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await assets.GetAsync(id, cancellationToken));

    [HttpGet("{id:guid}/schedule")]
    public async Task<ActionResult<IReadOnlyList<ScheduleRowDto>>> Schedule(Guid id, [FromQuery] int months, CancellationToken cancellationToken) =>
        Respond(await assets.ScheduleAsync(id, months == 0 ? 60 : months, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<AssetDto>> Create(CreateAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await assets.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{id:guid}/terms")]
    public async Task<ActionResult<AssetDto>> Correct(Guid id, AssetTermsRequest request, CancellationToken cancellationToken) =>
        Respond(await assets.CorrectAsync(id, request, cancellationToken));

    [HttpPut("{id:guid}/details")]
    public async Task<ActionResult<AssetDto>> UpdateDetails(Guid id, UpdateAssetDetailsRequest request, CancellationToken cancellationToken) =>
        Respond(await assets.UpdateDetailsAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<AssetDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await assets.ApproveAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<AssetDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await assets.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved record to the ledger (after fixing why it was refused).</summary>
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<AssetDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await assets.PostAsync(id, cancellationToken));

    /// <summary>Move the asset to another location (kept in its history; no approval, no journal).</summary>
    [HttpPost("{id:guid}/transfers")]
    public async Task<ActionResult<AssetDto>> Transfer(Guid id, TransferAssetRequest request, CancellationToken cancellationToken) =>
        Respond(await assets.TransferAsync(id, request, cancellationToken));

    [HttpGet("{id:guid}/transfers")]
    public async Task<ActionResult<IReadOnlyList<AssetTransferDto>>> Transfers(Guid id, CancellationToken cancellationToken) =>
        Respond(await assets.TransfersAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
