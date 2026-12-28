using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar/invoices")]
public sealed class ArInvoicesController(IArInvoiceService invoices) : ApiControllerBase
{
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InvoiceDto>>> List([FromQuery] string? customer, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await invoices.ListAsync(customer, openOnly, cancellationToken));

    [RequirePermission("fin.ar.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await invoices.GetAsync(id, cancellationToken));

    [RequirePermission("fin.ar.edit")]

    [HttpPost]
    public async Task<ActionResult<InvoiceDto>> Create(CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await invoices.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects an invoice that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ar.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<InvoiceDto>> Correct(Guid id, CreateInvoiceRequest request, CancellationToken cancellationToken) =>
        Respond(await invoices.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<InvoiceDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await invoices.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<InvoiceDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await invoices.RejectAsync(id, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
