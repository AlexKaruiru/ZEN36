using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Interfaces;
using Zen36.Modules.Procurement.Domain;

namespace Zen36.Modules.Procurement.Api.Controllers;

[Route("proc/purchase-orders")]
public sealed class PurchaseOrdersController(IPurchasingService purchasing) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PurchaseOrderDto>>> List([FromQuery] string? supplierCode, [FromQuery] OrderState? state, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListOrdersAsync(supplierCode, state, cancellationToken));

    [RequirePermission("proc.orders.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PurchaseOrderDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetOrderAsync(id, cancellationToken));

    [RequirePermission("proc.orders.edit")]

    [HttpPost]
    public async Task<ActionResult<PurchaseOrderDto>> Create(CreatePurchaseOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateOrderAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects an order that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("proc.orders.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PurchaseOrderDto>> Correct(Guid id, CreatePurchaseOrderRequest request, CancellationToken cancellationToken) =>
        Respond(await purchasing.CorrectOrderAsync(id, request, cancellationToken));

    [RequirePermission("proc.orders.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PurchaseOrderDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.ApproveOrderAsync(id, request, cancellationToken));

    [RequirePermission("proc.orders.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PurchaseOrderDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.RejectOrderAsync(id, request, cancellationToken));

    /// <summary>Short-close: nothing more is expected on this order.</summary>
    [RequirePermission("proc.orders.edit")]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<PurchaseOrderDto>> Close(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.CloseOrderAsync(id, cancellationToken));

    /// <summary>Cancel an approved order that has no receipts.</summary>
    [RequirePermission("proc.orders.edit")]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<PurchaseOrderDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.CancelOrderAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("proc/goods-receipts")]
public sealed class GoodsReceiptsController(IPurchasingService purchasing) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GoodsReceiptDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListReceiptsAsync(orderId, cancellationToken));

    [RequirePermission("proc.orders.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GoodsReceiptDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetReceiptAsync(id, cancellationToken));

    [RequirePermission("proc.receipts.edit")]

    [HttpPost]
    public async Task<ActionResult<GoodsReceiptDto>> Create(CreateGoodsReceiptRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateReceiptAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("proc.receipts.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<GoodsReceiptDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.ApproveReceiptAsync(id, request, cancellationToken));

    [RequirePermission("proc.receipts.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<GoodsReceiptDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.RejectReceiptAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved receipt to inventory (after fixing why it was refused).</summary>
    [RequirePermission("proc.receipts.approve")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<GoodsReceiptDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.PostReceiptAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("proc/supplier-invoices")]
public sealed class SupplierInvoicesController(IPurchasingService purchasing) : ApiControllerBase
{
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupplierInvoiceDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListInvoicesAsync(orderId, cancellationToken));

    [RequirePermission("proc.orders.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SupplierInvoiceDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetInvoiceAsync(id, cancellationToken));

    /// <summary>Match a supplier invoice to the order (3-way) and book it as an AP bill (finance approves the bill).</summary>
    [RequirePermission("proc.invoices.match")]
    [HttpPost]
    public async Task<ActionResult<SupplierInvoiceDto>> Create(CreateSupplierInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateInvoiceAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
