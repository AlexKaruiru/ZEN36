using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/exchange-rates")]
public sealed class ExchangeRatesController(IExchangeRateAdminService rates) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExchangeRateDto>>> List(
        [FromQuery] string? currency, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Ok(await rates.ListAsync(currency, from, to, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ExchangeRateDto>> Create(CreateExchangeRateRequest request, CancellationToken cancellationToken)
    {
        var result = await rates.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ExchangeRateDto>> Correct(Guid id, CorrectExchangeRateRequest request, CancellationToken cancellationToken) =>
        Respond(await rates.CorrectAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ExchangeRateDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await rates.ApproveAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ExchangeRateDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await rates.RejectAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/return")]
    public async Task<ActionResult<ExchangeRateDto>> Return(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await rates.ReturnAsync(id, request, cancellationToken));

    [HttpPost("convert")]
    public async Task<ActionResult<ConversionDto>> Convert(ConvertRequest request, CancellationToken cancellationToken) =>
        Respond(await rates.ConvertAsync(request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
