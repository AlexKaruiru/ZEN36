using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Domain;

namespace Zen36.Modules.Sales.Api.Controllers;

[Route("sales/sales-orders")]
public sealed class SalesOrdersController(ISellingService purchasing) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SalesOrderDto>>> List([FromQuery] string? customerCode, [FromQuery] OrderState? state, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListOrdersAsync(customerCode, state, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SalesOrderDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetOrderAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<SalesOrderDto>> Create(CreateSalesOrderRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateOrderAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<SalesOrderDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.ApproveOrderAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<SalesOrderDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.RejectOrderAsync(id, request, cancellationToken));

    /// <summary>Short-close: nothing more is expected on this order.</summary>
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<SalesOrderDto>> Close(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.CloseOrderAsync(id, cancellationToken));

    /// <summary>Cancel an approved order that has no deliveries.</summary>
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<SalesOrderDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.CancelOrderAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("sales/deliveries")]
public sealed class DeliverysController(ISellingService purchasing) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeliveryDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListDeliveriesAsync(orderId, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DeliveryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetDeliveryAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<DeliveryDto>> Create(CreateDeliveryRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateDeliveryAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<DeliveryDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.ApproveDeliveryAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<DeliveryDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await purchasing.RejectDeliveryAsync(id, request, cancellationToken));

    /// <summary>Retry sending an approved delivery to inventory (after fixing why it was refused).</summary>
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<DeliveryDto>> Post(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.PostDeliveryAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("sales/sales-invoices")]
public sealed class SalesInvoicesController(ISellingService purchasing) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SalesInvoiceDto>>> List([FromQuery] Guid? orderId, CancellationToken cancellationToken) =>
        Ok(await purchasing.ListInvoicesAsync(orderId, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SalesInvoiceDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await purchasing.GetInvoiceAsync(id, cancellationToken));

    /// <summary>Invoice delivered quantities at the order price; books an AR invoice (finance approves it).</summary>
    [HttpPost]
    public async Task<ActionResult<SalesInvoiceDto>> Create(CreateSalesInvoiceRequest request, CancellationToken cancellationToken)
    {
        var result = await purchasing.CreateInvoiceAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
