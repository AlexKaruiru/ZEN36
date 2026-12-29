using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;

namespace Zen36.Modules.Sales.Api.Controllers;

[Route("sales/returns")]
public sealed class SalesReturnsController(ISalesReturnService returns) : ApiControllerBase
{
    [RequirePermission("sales.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SalesReturnDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await returns.ListAsync(orderId, cancellationToken));

    [RequirePermission("sales.orders.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SalesReturnDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await returns.GetAsync(id, cancellationToken));

    [RequirePermission("sales.deliveries.edit")]
    [HttpPost]
    public async Task<ActionResult<SalesReturnDto>> Create(CreateSalesReturnRequest request, CancellationToken cancellationToken)
    {
        var result = await returns.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("sales.deliveries.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<SalesReturnDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await returns.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("sales.deliveries.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<SalesReturnDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await returns.RejectAsync(id, request, cancellationToken));

    /// <summary>Books an approved return again (after fixing why it was refused).</summary>
    [RequirePermission("sales.deliveries.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<SalesReturnDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await returns.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
