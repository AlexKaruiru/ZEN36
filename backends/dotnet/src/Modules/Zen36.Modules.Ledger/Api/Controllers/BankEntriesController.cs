using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/bank/entries")]
public sealed class BankEntriesController(IBankService bank) : ApiControllerBase
{
    [RequirePermission("fin.bank.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BankEntryDto>>> List([FromQuery] string? bankAccount, CancellationToken cancellationToken) =>
        Ok(await bank.ListEntriesAsync(bankAccount, cancellationToken));

    [RequirePermission("fin.bank.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BankEntryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await bank.GetEntryAsync(id, cancellationToken));

    [RequirePermission("fin.bank.edit")]

    [HttpPost]
    public async Task<ActionResult<BankEntryDto>> Create(CreateBankEntryRequest request, CancellationToken cancellationToken)
    {
        var result = await bank.CreateEntryAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    /// <summary>Corrects an entry that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it.</summary>
    [RequirePermission("fin.bank.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<BankEntryDto>> Correct(Guid id, CreateBankEntryRequest request, CancellationToken cancellationToken) =>
        Respond(await bank.CorrectEntryAsync(id, request, cancellationToken));

    [RequirePermission("fin.bank.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<BankEntryDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await bank.ApproveEntryAsync(id, request, cancellationToken));

    [RequirePermission("fin.bank.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<BankEntryDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await bank.RejectEntryAsync(id, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
