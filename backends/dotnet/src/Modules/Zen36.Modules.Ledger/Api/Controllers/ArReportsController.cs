using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/ar")]
public sealed class ArReportsController(IArInvoiceService invoices) : ApiControllerBase
{
    /// <summary>Aged receivables: outstanding by days past due (current, 1-30, 31-60, 61-90, over 90).</summary>
    [RequirePermission("fin.ar.view")]
    [HttpGet("aging")]
    public async Task<ActionResult<IReadOnlyList<AgingRowDto>>> Aging([FromQuery] DateOnly? asOf, CancellationToken cancellationToken) =>
        Ok(await invoices.AgingAsync(asOf, cancellationToken));
}
