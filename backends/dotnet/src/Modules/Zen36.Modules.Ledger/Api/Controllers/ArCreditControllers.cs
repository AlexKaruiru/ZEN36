using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar/credit-notes")]
public sealed class ArCreditNotesController(ITradeNoteService notes) : ApiControllerBase
{
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TradeNoteDto>>> List([FromQuery] string? customer, [FromQuery] Guid? documentId, CancellationToken cancellationToken) =>
        Ok(await notes.ListAsync(TradeSide.Receivable, customer, documentId, cancellationToken));

    [RequirePermission("fin.ar.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TradeNoteDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await notes.GetAsync(TradeSide.Receivable, id, cancellationToken));

    [RequirePermission("fin.ar.edit")]
    [HttpPost]
    public async Task<ActionResult<TradeNoteDto>> Create(SaveTradeNoteRequest request, CancellationToken cancellationToken)
    {
        var result = await notes.SaveAsync(TradeSide.Receivable, null, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ar.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TradeNoteDto>> Correct(Guid id, SaveTradeNoteRequest request, CancellationToken cancellationToken) =>
        Respond(await notes.SaveAsync(TradeSide.Receivable, id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<TradeNoteDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await notes.DecideAsync(TradeSide.Receivable, id, true, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<TradeNoteDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await notes.DecideAsync(TradeSide.Receivable, id, false, request, cancellationToken));

    private ActionResult<TradeNoteDto> Respond(SharedKernel.Result<TradeNoteDto> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("ledger/ar/refunds")]
public sealed class ArRefundsController(ITradeCreditService credits) : ApiControllerBase
{
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RefundDto>>> List([FromQuery] string? customer, CancellationToken cancellationToken) =>
        Ok(await credits.ListRefundsAsync(TradeSide.Receivable, customer, cancellationToken));

    [RequirePermission("fin.ar.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RefundDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await credits.GetRefundAsync(TradeSide.Receivable, id, cancellationToken));

    [RequirePermission("fin.ar.edit")]
    [HttpPost]
    public async Task<ActionResult<RefundDto>> Create(SaveRefundRequest request, CancellationToken cancellationToken)
    {
        var result = await credits.SaveRefundAsync(TradeSide.Receivable, null, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ar.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<RefundDto>> Correct(Guid id, SaveRefundRequest request, CancellationToken cancellationToken) =>
        Respond(await credits.SaveRefundAsync(TradeSide.Receivable, id, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<RefundDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await credits.DecideRefundAsync(TradeSide.Receivable, id, true, request, cancellationToken));

    [RequirePermission("fin.ar.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RefundDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await credits.DecideRefundAsync(TradeSide.Receivable, id, false, request, cancellationToken));

    private ActionResult<RefundDto> Respond(SharedKernel.Result<RefundDto> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("ledger/ar/credits")]
public sealed class ArCreditsController(ITradeCreditService credits) : ApiControllerBase
{
    /// <summary>What is left over from receipts, payments and notes, oldest first.</summary>
    [RequirePermission("fin.ar.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpenCreditDto>>> List([FromQuery] string? customer, CancellationToken cancellationToken) =>
        Ok(await credits.ListOpenAsync(TradeSide.Receivable, customer, cancellationToken));

    /// <summary>What credit was used for since: invoices or bills, and refunds.</summary>
    [RequirePermission("fin.ar.view")]
    [HttpGet("uses")]
    public async Task<ActionResult<IReadOnlyList<CreditUseDto>>> Uses([FromQuery] string? customer, [FromQuery] Guid? recordId, CancellationToken cancellationToken) =>
        Ok(await credits.ListUsesAsync(TradeSide.Receivable, customer, recordId, cancellationToken));

    [RequirePermission("fin.ar.edit")]
    [HttpPost("use")]
    public async Task<ActionResult<OpenCreditDto>> Use(UseCreditRequest request, CancellationToken cancellationToken)
    {
        var used = await credits.UseAsync(TradeSide.Receivable, request, cancellationToken);
        return used.IsSuccess ? Ok(used.Value) : ToProblem(used.Error);
    }
}
