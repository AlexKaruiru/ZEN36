using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/bank/statement-lines")]
public sealed class BankStatementLinesController(IBankReconciliationService reconciliation) : ApiControllerBase
{
    [RequirePermission("fin.bank.edit")]
    [HttpPost("{id:guid}/match")]
    public async Task<ActionResult<StatementLineDto>> Match(Guid id, MatchRequest request, CancellationToken cancellationToken) =>
        Respond(await reconciliation.MatchAsync(id, request, cancellationToken));

    [RequirePermission("fin.bank.edit")]

    [HttpPost("{id:guid}/unmatch")]
    public async Task<ActionResult<StatementLineDto>> Unmatch(Guid id, CancellationToken cancellationToken) =>
        Respond(await reconciliation.UnmatchAsync(id, cancellationToken));

    /// <summary>Only unmatched lines (e.g. a wrong import) can be deleted.</summary>
    [RequirePermission("fin.bank.edit")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await reconciliation.DeleteStatementLineAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : ToProblem(result.Error);
    }

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
