using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar/receipts")]
public sealed class ArReceiptsController(IArReceiptService receipts) : ApiControllerBase
{
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReceiptDto>>> List([FromQuery] string? customer, CancellationToken cancellationToken) =>
        Ok(await receipts.ListAsync(customer, cancellationToken));

    [RequirePermission("fin.ar.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReceiptDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await receipts.GetAsync(id, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPost]
    public async Task<ActionResult<ReceiptDto>> Create(CreateReceiptRequest request, CancellationToken cancellationToken)
    {
        var result = await receipts.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects a receipt that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ar.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ReceiptDto>> Correct(Guid id, CreateReceiptRequest request, CancellationToken cancellationToken) =>
        Respond(await receipts.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ReceiptDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await receipts.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ReceiptDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await receipts.RejectAsync(id, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
