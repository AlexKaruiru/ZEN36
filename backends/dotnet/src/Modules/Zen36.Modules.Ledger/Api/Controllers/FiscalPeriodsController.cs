using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("api/v1/ledger/periods")]
public sealed class FiscalPeriodsController(IFiscalPeriodService periods) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FiscalPeriodDto>>> List(CancellationToken cancellationToken) =>
        Ok(await periods.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<FiscalPeriodDto>> Create(CreateFiscalPeriodRequest request, CancellationToken cancellationToken)
    {
        var result = await periods.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<FiscalPeriodDto>> Close(Guid id, CancellationToken cancellationToken)
    {
        var result = await periods.CloseAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<FiscalPeriodDto>> Reopen(Guid id, CancellationToken cancellationToken)
    {
        var result = await periods.ReopenAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
    }
}
