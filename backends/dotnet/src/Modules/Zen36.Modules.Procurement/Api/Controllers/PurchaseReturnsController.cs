using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;

namespace Zen36.Modules.Procurement.Api.Controllers;

[Route("proc/returns")]
public sealed class PurchaseReturnsController(IPurchaseReturnService returns) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PurchaseReturnDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await returns.ListAsync(orderId, cancellationToken));

    [RequirePermission("proc.orders.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseReturnDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await returns.GetAsync(id, cancellationToken));

    [RequirePermission("proc.receipts.edit")]
    [HttpPost]
    public async Task<ActionResult<PurchaseReturnDto>> Create(CreatePurchaseReturnRequest request, CancellationToken cancellationToken)
    {
        var result = await returns.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PurchaseReturnDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await returns.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PurchaseReturnDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await returns.RejectAsync(id, request, cancellationToken));

    /// <summary>Books an approved return again (after fixing why it was refused).</summary>
    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<PurchaseReturnDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await returns.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
