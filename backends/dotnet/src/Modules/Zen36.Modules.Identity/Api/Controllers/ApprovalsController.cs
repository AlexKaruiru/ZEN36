using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Notifications;

namespace Zen36.Modules.Identity.Api.Controllers;

/// <param name="RecordType">As in the approval settings, e.g. "fin.ar_invoice".</param>
/// <param name="CurrencyCode">Null: the base currency.</param>
public sealed record WaitingApprovalDto(
    string RecordType, string Number, string? About, decimal? Amount, string? CurrencyCode, string Path, string? Maker, DateTimeOffset Since);

/// <summary>What waits for a decision in every module. Being signed in is enough: only what the user may decide on, or entered, is in it.</summary>
[Route("iam/approvals")]
public sealed class ApprovalsController(IWaitingApprovals approvals) : IdentityControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WaitingApprovalDto>>> List([FromQuery] bool mine, CancellationToken cancellationToken) =>
        Ok((await approvals.ListAsync(mine, cancellationToken))
            .Select(w => new WaitingApprovalDto(w.RecordType, w.Number, w.About, w.Amount, w.CurrencyCode, w.Path, w.Maker, w.Since)).ToList());
}
