using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;

namespace Zen36.Modules.FixedAssets.Api.Controllers;

[Route("fa/disposals")]
public sealed class DisposalsController(IDisposalService disposals) : ApiControllerBase
{
    [RequirePermission("fa.assets.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DisposalDto>>> List(CancellationToken cancellationToken) =>
        Ok(await disposals.ListAsync(cancellationToken));

    [RequirePermission("fa.assets.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DisposalDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await disposals.GetAsync(id, cancellationToken));

    [RequirePermission("fa.disposals.edit")]

    [HttpPost]
    public async Task<ActionResult<DisposalDto>> Create(CreateDisposalRequest request, CancellationToken cancellationToken)
    {
        var result = await disposals.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fa.disposals.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<DisposalDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await disposals.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fa.disposals.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<DisposalDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await disposals.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved record to the ledger (after fixing why it was refused).</summary>
    [RequirePermission("fa.disposals.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<DisposalDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await disposals.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
