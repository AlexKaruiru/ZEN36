using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/bank/accounts")]
public sealed class BankAccountsController(IBankService bank, IBankReconciliationService reconciliation) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BankAccountDto>>> List(CancellationToken cancellationToken) =>
        Ok(await bank.ListAccountsAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<BankAccountDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await bank.GetAccountAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<BankAccountDto>> Create(CreateBankAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await bank.CreateAccountAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<BankAccountDto>> Update(string code, UpdateBankAccountRequest request, CancellationToken cancellationToken) =>
        Respond(await bank.UpdateAccountAsync(code, request, cancellationToken));

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<BankAccountDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await bank.ActivateAccountAsync(code, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<BankAccountDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await bank.DeactivateAccountAsync(code, cancellationToken));

    [HttpGet("{code}/statement-lines")]
    public async Task<ActionResult<IReadOnlyList<StatementLineDto>>> Statement(string code, [FromQuery] bool unmatchedOnly, CancellationToken cancellationToken) =>
        Respond(await reconciliation.ListStatementAsync(code, unmatchedOnly, cancellationToken));

    [HttpPost("{code}/statement-lines")]
    public async Task<ActionResult<IReadOnlyList<StatementLineDto>>> Import(string code, ImportStatementRequest request, CancellationToken cancellationToken)
    {
        var result = await reconciliation.ImportStatementAsync(code, request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{code}/auto-match")]
    public async Task<ActionResult<AutoMatchDto>> AutoMatch(string code, CancellationToken cancellationToken) =>
        Respond(await reconciliation.AutoMatchAsync(code, cancellationToken));

    [HttpGet("{code}/reconciliation")]
    public async Task<ActionResult<ReconciliationDto>> Reconciliation(string code, [FromQuery] DateOnly? asOf, CancellationToken cancellationToken) =>
        Respond(await reconciliation.ReconciliationAsync(code, asOf, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
