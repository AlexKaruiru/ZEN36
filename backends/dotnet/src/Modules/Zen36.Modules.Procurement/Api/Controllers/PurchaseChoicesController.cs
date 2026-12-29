using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Application.Services;

namespace Zen36.Modules.Procurement.Api.Controllers;

[Route("proc/choices")]
public sealed class PurchaseChoicesController(PurchaseChoicesService choices) : ApiControllerBase
{
    /// <summary>What the purchase forms offer, for users who may see neither the ledger nor the inventory.</summary>
    [RequirePermission("proc.orders.view")]
    [HttpGet]
    public async Task<ActionResult<PurchaseChoicesDto>> Get(CancellationToken cancellationToken) => Ok(await choices.GetAsync(cancellationToken));
}
