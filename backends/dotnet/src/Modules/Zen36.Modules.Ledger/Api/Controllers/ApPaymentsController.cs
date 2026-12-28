using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ap/payments")]
public sealed class ApPaymentsController(IApPaymentService payments) : ApiControllerBase
{
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> List([FromQuery] string? supplier, CancellationToken cancellationToken) =>
        Ok(await payments.ListAsync(supplier, cancellationToken));

    [RequirePermission("fin.ap.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await payments.GetAsync(id, cancellationToken));

    [RequirePermission("fin.ap.edit")]

    [HttpPost]
    public async Task<ActionResult<PaymentDto>> Create(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await payments.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects a payment that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ap.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PaymentDto>> Correct(Guid id, CreatePaymentRequest request, CancellationToken cancellationToken) =>
        Respond(await payments.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PaymentDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payments.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PaymentDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payments.RejectAsync(id, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
