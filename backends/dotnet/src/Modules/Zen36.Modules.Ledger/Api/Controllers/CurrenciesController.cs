using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/currencies")]
public sealed class CurrenciesController(ICurrencyService currencies) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CurrencyDto>>> List(CancellationToken cancellationToken) =>
        Ok(await currencies.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CurrencyDto>> Create(CreateCurrencyRequest request, CancellationToken cancellationToken)
    {
        var result = await currencies.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<CurrencyDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await currencies.ActivateAsync(code, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<CurrencyDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await currencies.DeactivateAsync(code, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
