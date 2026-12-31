using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Domain;

namespace Zen36.Modules.Inventory.Api.Controllers;

[Route("inv/stock-documents")]
public sealed class StockDocumentsController(IStockService stock) : ApiControllerBase
{
    [RequirePermission("inv.stock.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StockDocumentDto>>> List([FromQuery] StockDocumentKind? kind, CancellationToken cancellationToken) =>
        Ok(await stock.ListAsync(kind, cancellationToken));

    [RequirePermission("inv.stock.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StockDocumentDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await stock.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<StockDocumentDto>> Create(CreateStockDocumentRequest request, CancellationToken cancellationToken)
    {
        var result = await stock.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects a document that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StockDocumentDto>> Correct(Guid id, CreateStockDocumentRequest request, CancellationToken cancellationToken) =>
        Respond(await stock.CorrectAsync(id, request, cancellationToken));

    [RequirePermission("inv.documents.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<StockDocumentDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await stock.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("inv.documents.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<StockDocumentDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await stock.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved document to the ledger (after fixing why it was refused).</summary>
    [RequirePermission("inv.documents.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<StockDocumentDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await stock.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

/// <summary>Goods on the way between warehouses, and their arrival. An arrival is a stock document: it is read, approved and rejected as one.</summary>
[Route("inv")]
public sealed class ArrivalsController(IStockService stock) : ApiControllerBase
{
    [RequirePermission("inv.stock.view")]
    [HttpGet("on-the-way")]
    public async Task<ActionResult<IReadOnlyList<OnTheWayDto>>> List(CancellationToken cancellationToken) => Ok(await stock.OnTheWayAsync(cancellationToken));

    /// <summary>One transfer, also when everything has arrived.</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("on-the-way/{transferId:guid}")]
    public async Task<ActionResult<OnTheWayDto>> Get(Guid transferId, CancellationToken cancellationToken) => OkOrProblem(await stock.OnTheWayAsync(transferId, cancellationToken));

    [RequirePermission("inv.receipts.edit")]
    [HttpPost("arrivals")]
    public async Task<ActionResult<StockDocumentDto>> Create(CreateArrivalRequest request, CancellationToken cancellationToken)
    {
        var result = await stock.ArriveAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }
}

[Route("inv")]
public sealed class StockReportsController(IStockService stock, IInventorySetupService setup) : ApiControllerBase
{
    /// <summary>Accounts to choose from for items, receipts and issues.</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("accounts")]
    public async Task<ActionResult<IReadOnlyList<StockAccountDto>>> Accounts(CancellationToken cancellationToken) =>
        Ok(await setup.ListAccountsAsync(cancellationToken));

    [RequirePermission("inv.stock.view")]
    [HttpGet("tax-codes")]
    public async Task<ActionResult<IReadOnlyList<ItemTaxCodeDto>>> TaxCodes(CancellationToken cancellationToken) =>
        Ok(await setup.ListTaxCodesAsync(cancellationToken));

    /// <summary>On hand, value and average cost per item per warehouse (stock valuation).</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("balances")]
    public async Task<ActionResult<IReadOnlyList<StockBalanceDto>>> Balances(
        [FromQuery] string? itemCode, [FromQuery] string? warehouseCode, [FromQuery] bool includeZero, CancellationToken cancellationToken) =>
        Ok(await stock.BalancesAsync(itemCode, warehouseCode, includeZero, cancellationToken));

    /// <summary>Batches on hand per warehouse, those that expire first at the top.</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("batches")]
    public async Task<ActionResult<IReadOnlyList<BatchOnHandDto>>> Batches(
        [FromQuery] string? itemCode, [FromQuery] string? warehouseCode, [FromQuery] int? expiringInDays, [FromQuery] bool includeZero, CancellationToken cancellationToken) =>
        Ok(await stock.BatchesAsync(itemCode, warehouseCode, expiringInDays, includeZero, cancellationToken));

    /// <summary>Where a batch came from and where it went, for a recall.</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("batch-moves")]
    public async Task<ActionResult<IReadOnlyList<BatchMoveDto>>> BatchMoves([FromQuery] string itemCode, [FromQuery] string batch, CancellationToken cancellationToken) =>
        Respond(await stock.BatchMovesAsync(itemCode, batch, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    /// <summary>Active items at or below their reorder level (all warehouses together).</summary>
    [RequirePermission("inv.stock.view")]
    [HttpGet("reorder")]
    public async Task<ActionResult<IReadOnlyList<ReorderRowDto>>> Reorder(CancellationToken cancellationToken) =>
        Ok(await stock.ReorderAsync(cancellationToken));
}
