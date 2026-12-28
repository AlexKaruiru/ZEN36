using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ap/bills")]
public sealed class ApBillsController(IApBillService bills) : ApiControllerBase
{
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BillDto>>> List([FromQuery] string? supplier, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await bills.ListAsync(supplier, openOnly, cancellationToken));

    [RequirePermission("fin.ap.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BillDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await bills.GetAsync(id, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPost]
    public async Task<ActionResult<BillDto>> Create(CreateBillRequest request, CancellationToken cancellationToken)
    {
        var result = await bills.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects a bill that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ap.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BillDto>> Correct(Guid id, CreateBillRequest request, CancellationToken cancellationToken) =>
        Respond(await bills.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<BillDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await bills.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<BillDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await bills.RejectAsync(id, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
