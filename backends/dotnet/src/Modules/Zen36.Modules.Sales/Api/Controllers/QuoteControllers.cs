using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Application.Services;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Api.Controllers;

[Route("sales/quotes")]
public sealed class QuotesController(IQuoteService quotes) : ApiControllerBase
{
    [RequirePermission("sales.orders.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SalesQuoteDto>>> List([FromQuery] QuoteOutcome? outcome, CancellationToken ct) => Ok(await quotes.ListAsync(outcome, ct));

    [RequirePermission("sales.orders.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SalesQuoteDto>> Get(Guid id, CancellationToken ct) => Respond(await quotes.GetAsync(id, ct));

    [RequirePermission("sales.orders.edit")]
    [HttpPost]
    public async Task<ActionResult<SalesQuoteDto>> Create(CreateSalesQuoteRequest request, CancellationToken ct)
    {
        var result = await quotes.CreateAsync(request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects a quote that still waits for approval; it keeps its number and waits again.</summary>
    [RequirePermission("sales.orders.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SalesQuoteDto>> Correct(Guid id, CreateSalesQuoteRequest request, CancellationToken ct) => Respond(await quotes.CorrectAsync(id, request, ct));

    [RequirePermission("sales.orders.approve")]
    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<SalesQuoteDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken ct) => Respond(await quotes.ApproveAsync(id, request, ct));

    [RequirePermission("sales.orders.approve")]
    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<SalesQuoteDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken ct) => Respond(await quotes.RejectAsync(id, request, ct));

    /// <summary>The customer said no.</summary>
    [RequirePermission("sales.orders.edit")]
    [HttpPost("{id:guid}/decline")]
    public async Task<ActionResult<SalesQuoteDto>> Decline(Guid id, DeclineQuoteRequest request, CancellationToken ct) => Respond(await quotes.DeclineAsync(id, request, ct));

    /// <summary>The same prices for longer.</summary>
    [RequirePermission("sales.orders.edit")]
    [HttpPost("{id:guid}/extend")]
    public async Task<ActionResult<SalesQuoteDto>> Extend(Guid id, ExtendQuoteRequest request, CancellationToken ct) => Respond(await quotes.ExtendAsync(id, request, ct));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("sales")]
public sealed class PricesController(IPriceService prices, SalesChoicesService choices) : ApiControllerBase
{
    /// <summary>What the sales forms offer, for users who may see neither the ledger nor the inventory.</summary>
    [RequirePermission("sales.orders.view")]
    [HttpGet("choices")]
    public async Task<ActionResult<SalesChoicesDto>> Choices(CancellationToken ct) => Ok(await choices.GetAsync(ct));

    /// <summary>What to propose on a quote or order, for a customer or (without one) for anybody in a currency.</summary>
    [RequirePermission("sales.orders.view")]
    [HttpGet("prices")]
    public async Task<ActionResult<SalePricesDto>> Propose([FromQuery] string? customerCode, [FromQuery] string? currencyCode, [FromQuery] DateOnly date, CancellationToken ct) =>
        Respond(await prices.ProposeAsync(customerCode, currencyCode, date, ct));

    [RequirePermission("sales.orders.view")]
    [HttpGet("price-lists")]
    public async Task<ActionResult<IReadOnlyList<PriceListDto>>> List(CancellationToken ct) => Ok(await prices.ListAsync(ct));

    [RequirePermission("sales.orders.view")]
    [HttpGet("price-lists/{code}")]
    public async Task<ActionResult<PriceListPricesDto>> Get(string code, CancellationToken ct) => Respond(await prices.GetAsync(code, ct));

    [RequirePermission("sales.prices.edit")]
    [HttpPost("price-lists")]
    public async Task<ActionResult<PriceListPricesDto>> Create(CreatePriceListRequest request, CancellationToken ct)
    {
        var result = await prices.CreateAsync(request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("sales.prices.edit")]
    [HttpPut("price-lists/{code}")]
    public async Task<ActionResult<PriceListPricesDto>> Update(string code, UpdatePriceListRequest request, CancellationToken ct) => Respond(await prices.UpdateAsync(code, request, ct));

    /// <summary>Adds prices, or corrects those with the same item, quantity and day. All of them or none.</summary>
    [RequirePermission("sales.prices.edit")]
    [HttpPost("price-lists/{code}/prices")]
    public async Task<ActionResult<PriceListPricesDto>> SetPrices(string code, SetPricesRequest request, CancellationToken ct) => Respond(await prices.SetPricesAsync(code, request, ct));

    [RequirePermission("sales.prices.edit")]
    [HttpDelete("price-lists/{code}/prices/{priceId:guid}")]
    public async Task<ActionResult<PriceListPricesDto>> RemovePrice(string code, Guid priceId, CancellationToken ct) => Respond(await prices.RemovePriceAsync(code, priceId, ct));

    [RequirePermission("sales.orders.view")]
    [HttpGet("customer-terms")]
    public async Task<ActionResult<IReadOnlyList<CustomerTermsDto>>> Terms(CancellationToken ct) => Ok(await prices.ListTermsAsync(ct));

    /// <summary>A price list and a discount of the customer's own; neither: back to what everybody has.</summary>
    [RequirePermission("sales.prices.edit")]
    [HttpPut("customer-terms/{customerCode}")]
    public async Task<ActionResult<CustomerTermsDto>> SetTerms(string customerCode, SetCustomerTermsRequest request, CancellationToken ct) =>
        Respond(await prices.SetTermsAsync(customerCode, request, ct));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
