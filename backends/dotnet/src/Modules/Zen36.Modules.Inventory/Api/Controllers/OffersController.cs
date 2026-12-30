using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Api.Controllers;

/// <summary>Offers to customers, for a time.</summary>
[Route("inv/offers")]
public sealed class OffersController(IOfferService offers) : ApiControllerBase
{
    [RequirePermission("inv.stock.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OfferDto>>> List(CancellationToken cancellationToken) => Ok(await offers.ListAsync(cancellationToken));

    [RequirePermission("inv.stock.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OfferDto>> Get(Guid id, CancellationToken cancellationToken) => OkOrProblem(await offers.GetAsync(id, cancellationToken));

    [RequirePermission("inv.setup.edit")]
    [HttpPost]
    public async Task<ActionResult<OfferDto>> Create(SaveOfferRequest request, CancellationToken cancellationToken)
    {
        var result = await offers.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>It waits for approval again, and does not run until then.</summary>
    [RequirePermission("inv.setup.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OfferDto>> Correct(Guid id, SaveOfferRequest request, CancellationToken cancellationToken) =>
        OkOrProblem(await offers.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("inv.documents.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<OfferDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        OkOrProblem(await offers.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("inv.documents.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<OfferDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        OkOrProblem(await offers.RejectAsync(id, request, cancellationToken));

    [RequirePermission("inv.setup.edit")]
    [HttpPost("{id:guid}/stop")]
    public async Task<ActionResult<OfferDto>> Stop(Guid id, CancellationToken cancellationToken) => OkOrProblem(await offers.StopAsync(id, cancellationToken));
}
