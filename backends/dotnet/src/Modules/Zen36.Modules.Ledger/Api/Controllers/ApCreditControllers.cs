using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ap/debit-notes")]
public sealed class ApDebitNotesController(ITradeNoteService notes) : ApiControllerBase
{
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TradeNoteDto>>> List([FromQuery] string? supplier, [FromQuery] Guid? documentId, CancellationToken cancellationToken) =>
        Ok(await notes.ListAsync(TradeSide.Payable, supplier, documentId, cancellationToken));

    [RequirePermission("fin.ap.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TradeNoteDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await notes.GetAsync(TradeSide.Payable, id, cancellationToken));

    [RequirePermission("fin.ap.edit")]
    [HttpPost]
    public async Task<ActionResult<TradeNoteDto>> Create(SaveTradeNoteRequest request, CancellationToken cancellationToken)
    {
        var result = await notes.SaveAsync(TradeSide.Payable, null, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ap.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TradeNoteDto>> Correct(Guid id, SaveTradeNoteRequest request, CancellationToken cancellationToken) =>
        Respond(await notes.SaveAsync(TradeSide.Payable, id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<TradeNoteDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await notes.DecideAsync(TradeSide.Payable, id, true, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<TradeNoteDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await notes.DecideAsync(TradeSide.Payable, id, false, request, cancellationToken));

    private ActionResult<TradeNoteDto> Respond(SharedKernel.Result<TradeNoteDto> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("ledger/ap/refunds")]
public sealed class ApRefundsController(ITradeCreditService credits) : ApiControllerBase
{
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RefundDto>>> List([FromQuery] string? supplier, CancellationToken cancellationToken) =>
        Ok(await credits.ListRefundsAsync(TradeSide.Payable, supplier, cancellationToken));

    [RequirePermission("fin.ap.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RefundDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await credits.GetRefundAsync(TradeSide.Payable, id, cancellationToken));

    [RequirePermission("fin.ap.edit")]
    [HttpPost]
    public async Task<ActionResult<RefundDto>> Create(SaveRefundRequest request, CancellationToken cancellationToken)
    {
        var result = await credits.SaveRefundAsync(TradeSide.Payable, null, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects one that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.ap.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<RefundDto>> Correct(Guid id, SaveRefundRequest request, CancellationToken cancellationToken) =>
        Respond(await credits.SaveRefundAsync(TradeSide.Payable, id, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<RefundDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await credits.DecideRefundAsync(TradeSide.Payable, id, true, request, cancellationToken));

    [RequirePermission("fin.ap.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<RefundDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await credits.DecideRefundAsync(TradeSide.Payable, id, false, request, cancellationToken));

    private ActionResult<RefundDto> Respond(SharedKernel.Result<RefundDto> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("ledger/ap/credits")]
public sealed class ApCreditsController(ITradeCreditService credits) : ApiControllerBase
{
    /// <summary>What is left over from receipts, payments and notes, oldest first.</summary>
    [RequirePermission("fin.ap.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpenCreditDto>>> List([FromQuery] string? supplier, CancellationToken cancellationToken) =>
        Ok(await credits.ListOpenAsync(TradeSide.Payable, supplier, cancellationToken));

    /// <summary>What credit was used for since: invoices or bills, and refunds.</summary>
    [RequirePermission("fin.ap.view")]
    [HttpGet("uses")]
    public async Task<ActionResult<IReadOnlyList<CreditUseDto>>> Uses([FromQuery] string? supplier, [FromQuery] Guid? recordId, CancellationToken cancellationToken) =>
        Ok(await credits.ListUsesAsync(TradeSide.Payable, supplier, recordId, cancellationToken));

    [RequirePermission("fin.ap.edit")]
    [HttpPost("use")]
    public async Task<ActionResult<OpenCreditDto>> Use(UseCreditRequest request, CancellationToken cancellationToken)
    {
        var used = await credits.UseAsync(TradeSide.Payable, request, cancellationToken);
        return used.IsSuccess ? Ok(used.Value) : ToProblem(used.Error);
    }
}
