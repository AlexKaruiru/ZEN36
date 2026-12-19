using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;

namespace Zen36.Modules.Inventory.Api.Controllers;

[Route("inv/warehouses")]
public sealed class WarehousesController(IInventorySetupService setup) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WarehouseDto>>> List(CancellationToken cancellationToken) =>
        Ok(await setup.ListWarehousesAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<WarehouseDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await setup.GetWarehouseAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<WarehouseDto>> Create(CreateWarehouseRequest request, CancellationToken cancellationToken)
    {
        var result = await setup.CreateWarehouseAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<WarehouseDto>> Update(string code, UpdateWarehouseRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.UpdateWarehouseAsync(code, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("inv/items")]
public sealed class ItemsController(IInventorySetupService setup, IStockService stock) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ItemDto>>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        Ok(await setup.ListItemsAsync(includeInactive, cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<ItemDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await setup.GetItemAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ItemDto>> Create(CreateItemRequest request, CancellationToken cancellationToken)
    {
        var result = await setup.CreateItemAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<ItemDto>> Update(string code, UpdateItemRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.UpdateItemAsync(code, request, cancellationToken));

    /// <summary>Stock card: every movement of the item, with the balance after each.</summary>
    [HttpGet("{code}/moves")]
    public async Task<ActionResult<IReadOnlyList<StockMoveDto>>> Moves(
        string code, [FromQuery] string? warehouseCode, [FromQuery] DateOnly? start, [FromQuery] DateOnly? end, CancellationToken cancellationToken) =>
        Respond(await stock.MovesAsync(code, warehouseCode, start, end, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
