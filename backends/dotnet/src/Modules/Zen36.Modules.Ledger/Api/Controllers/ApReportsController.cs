using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ap")]
public sealed class ApReportsController(IApBillService bills) : ApiControllerBase
{
    /// <summary>Aged payables: what we owe by days past due (current, 1-30, 31-60, 61-90, over 90).</summary>
    [RequirePermission("fin.ap.view")]
    [HttpGet("aging")]
    public async Task<ActionResult<IReadOnlyList<ApAgingRowDto>>> Aging([FromQuery] DateOnly? asOf, CancellationToken cancellationToken) =>
        Ok(await bills.AgingAsync(asOf, cancellationToken));
}
