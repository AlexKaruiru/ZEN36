using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Pos.Application.Dtos;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Pos.Api.Controllers;

public abstract class PosControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("pos/payment-methods")]
public sealed class PaymentMethodsController(IPosService pos) : PosControllerBase
{
    [RequirePermission("pos.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PaymentMethodDto>>> List(CancellationToken cancellationToken) => Ok(await pos.ListMethodsAsync(cancellationToken));

    [RequirePermission("pos.setup.manage")]

    [HttpPost]
    public async Task<ActionResult<PaymentMethodDto>> Create(CreatePaymentMethodRequest request, CancellationToken cancellationToken) =>
        Created(await pos.CreateMethodAsync(request, cancellationToken));

    [RequirePermission("pos.setup.manage")]

    [HttpPost("{code}/active")]
    public async Task<ActionResult<PaymentMethodDto>> SetActive(string code, SetActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await pos.SetMethodActiveAsync(code, request, cancellationToken));
}

/// <summary>Why cash goes into or out of a drawer other than by selling.</summary>
[Route("pos/cash-reasons")]
public sealed class CashReasonsController(ICashMovementService cash) : PosControllerBase
{
    [RequirePermission("pos.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CashReasonDto>>> List(CancellationToken cancellationToken) => Ok(await cash.ListReasonsAsync(cancellationToken));

    [RequirePermission("pos.setup.manage")]
    [HttpPost]
    public async Task<ActionResult<CashReasonDto>> Create(CreateCashReasonRequest request, CancellationToken cancellationToken) =>
        Created(await cash.CreateReasonAsync(request, cancellationToken));

    [RequirePermission("pos.setup.manage")]
    [HttpPost("{code}/active")]
    public async Task<ActionResult<CashReasonDto>> SetActive(string code, SetActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await cash.SetReasonActiveAsync(code, request, cancellationToken));
}

[Route("pos/shifts/{shiftId:guid}/cash-movements")]
public sealed class CashMovementsController(ICashMovementService cash) : PosControllerBase
{
    [RequirePermission("pos.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CashMovementDto>>> List(Guid shiftId, CancellationToken cancellationToken) => Respond(await cash.ListAsync(shiftId, cancellationToken));

    [RequirePermission("pos.shifts.close")]
    [HttpPost]
    public async Task<ActionResult<CashMovementDto>> Record(Guid shiftId, RecordCashRequest request, CancellationToken cancellationToken) =>
        Respond(await cash.RecordAsync(shiftId, request, cancellationToken));

    [RequirePermission("pos.sales.void")]
    [HttpPost("{id:guid}/void")]
    public async Task<ActionResult<CashMovementDto>> Void(Guid shiftId, Guid id, VoidSaleRequest request, CancellationToken cancellationToken) =>
        Respond(await cash.VoidAsync(shiftId, id, request, cancellationToken));
}

[Route("pos/tills")]
public sealed class TillsController(IPosService pos, ITillCatalogService catalog) : PosControllerBase
{
    /// <summary>What the till can sell: items with stock and last price, and tax codes.</summary>
    [RequirePermission("pos.sales.create")]
    [HttpGet("{code}/catalog")]
    public async Task<ActionResult<TillCatalogDto>> Catalog(string code, CancellationToken cancellationToken) => Respond(await catalog.GetAsync(code, cancellationToken));

    [RequirePermission("pos.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TillDto>>> List(CancellationToken cancellationToken) => Ok(await pos.ListTillsAsync(cancellationToken));

    [RequirePermission("pos.setup.manage")]

    [HttpPost]
    public async Task<ActionResult<TillDto>> Create(CreateTillRequest request, CancellationToken cancellationToken) =>
        Created(await pos.CreateTillAsync(request, cancellationToken));

    [RequirePermission("pos.setup.manage")]

    [HttpPost("{code}/active")]
    public async Task<ActionResult<TillDto>> SetActive(string code, SetActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await pos.SetTillActiveAsync(code, request, cancellationToken));
}

[Route("pos/shifts")]
public sealed class ShiftsController(IPosService pos) : PosControllerBase
{
    [RequirePermission("pos.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShiftDto>>> List([FromQuery] string? tillCode, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await pos.ListShiftsAsync(tillCode, openOnly, cancellationToken));

    /// <summary>Running (X) totals while open, final (Z) figures once closed.</summary>
    [RequirePermission("pos.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ShiftDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await pos.GetShiftAsync(id, cancellationToken));

    [RequirePermission("pos.shifts.open")]

    [HttpPost]
    public async Task<ActionResult<ShiftDto>> Open(OpenShiftRequest request, CancellationToken cancellationToken) =>
        Created(await pos.OpenShiftAsync(request, cancellationToken));

    /// <summary>No more sales; the till is free for the next shift and the drawer is counted later.</summary>
    [RequirePermission("pos.shifts.close")]
    [HttpPost("{id:guid}/end-selling")]
    public async Task<ActionResult<ShiftDto>> EndSelling(Guid id, CancellationToken cancellationToken) => Respond(await pos.EndSellingAsync(id, cancellationToken));

    /// <summary>Cash-up: counted cash vs expected, then one journal and one stock issue for the shift.</summary>
    [RequirePermission("pos.shifts.close")]
    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<ShiftDto>> Close(Guid id, CloseShiftRequest request, CancellationToken cancellationToken) =>
        Respond(await pos.CloseShiftAsync(id, request, cancellationToken));

    /// <summary>Retry a closed shift's posting after the ledger or stock refused it (never posts twice).</summary>
    [RequirePermission("pos.posting.retry")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<ShiftDto>> Post(Guid id, CancellationToken cancellationToken) => Respond(await pos.RetryShiftPostingAsync(id, cancellationToken));

    [RequirePermission("pos.view")]

    [HttpGet("{id:guid}/sales")]
    public async Task<ActionResult<IReadOnlyList<SaleDto>>> Sales(Guid id, CancellationToken cancellationToken) => Respond(await pos.ListSalesAsync(id, cancellationToken));
}

/// <summary>Baskets set aside at a till; the shift is the one that asks.</summary>
[Route("pos/shifts/{shiftId:guid}/held")]
public sealed class PosHeldSalesController(IHeldSaleService held) : PosControllerBase
{
    [RequirePermission("pos.sales.create")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HeldSaleDto>>> List(Guid shiftId, CancellationToken cancellationToken) => Respond(await held.ListAsync(shiftId, cancellationToken));

    [RequirePermission("pos.sales.create")]
    [HttpPost]
    public async Task<ActionResult<HeldSaleDto>> Hold(Guid shiftId, HoldSaleRequest request, CancellationToken cancellationToken) =>
        Respond(await held.HoldAsync(shiftId, request, cancellationToken));

    [RequirePermission("pos.sales.create")]
    [HttpPost("{id:guid}/recall")]
    public async Task<ActionResult<HeldSaleDto>> Recall(Guid shiftId, Guid id, CancellationToken cancellationToken) => Respond(await held.RecallAsync(shiftId, id, cancellationToken));

    [RequirePermission("pos.sales.create")]
    [HttpPost("{id:guid}/discard")]
    public async Task<ActionResult<HeldSaleDto>> Discard(Guid shiftId, Guid id, CancellationToken cancellationToken) => Respond(await held.DiscardAsync(shiftId, id, cancellationToken));
}

[Route("pos/sales")]
public sealed class PosSalesController(IPosService pos) : PosControllerBase
{
    [RequirePermission("pos.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SaleDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await pos.GetSaleAsync(id, cancellationToken));

    /// <summary>201 for a new sale; 200 with the first sale when the clientReference was already synced (offline till retry).</summary>
    [RequirePermission("pos.sales.create")]
    [HttpPost]
    public async Task<ActionResult<SaleDto>> Create(CreateSaleRequest request, CancellationToken cancellationToken)
    {
        var result = await pos.CreateSaleAsync(request, cancellationToken);
        if (result.IsFailure)
        {
            return ToProblem(result.Error);
        }

        return result.Value.Created ? StatusCode(StatusCodes.Status201Created, result.Value.Sale) : Ok(result.Value.Sale);
    }

    [RequirePermission("pos.sales.void")]

    [HttpPost("{id:guid}/void")]
    public async Task<ActionResult<SaleDto>> Void(Guid id, VoidSaleRequest request, CancellationToken cancellationToken) =>
        Respond(await pos.VoidSaleAsync(id, request, cancellationToken));
}
