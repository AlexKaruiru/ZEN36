using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/budgets")]
public sealed class BudgetsController(IBudgetAdminService budgets) : ApiControllerBase
{
    [RequirePermission("fin.budgets.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetDto>>> List(CancellationToken cancellationToken) =>
        Ok(await budgets.ListAsync(cancellationToken));

    [RequirePermission("fin.budgets.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<BudgetDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await budgets.GetAsync(code, cancellationToken));

    [RequirePermission("fin.budgets.edit")]

    [HttpPost]
    public async Task<ActionResult<BudgetDto>> Create(CreateBudgetRequest request, CancellationToken cancellationToken)
    {
        var result = await budgets.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("fin.budgets.edit")]

    [HttpPut("{code}")]
    public async Task<ActionResult<BudgetDto>> Update(string code, UpdateBudgetRequest request, CancellationToken cancellationToken) =>
        Respond(await budgets.UpdateAsync(code, request, cancellationToken));

    [RequirePermission("fin.budgets.approve")]

    [HttpPost("{code}/approve")]
    public async Task<ActionResult<BudgetDto>> Approve(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await budgets.ApproveAsync(code, request, cancellationToken));

    [RequirePermission("fin.budgets.approve")]

    [HttpPost("{code}/reject")]
    public async Task<ActionResult<BudgetDto>> Reject(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await budgets.RejectAsync(code, request, cancellationToken));

    [RequirePermission("fin.budgets.approve")]

    [HttpPost("{code}/return")]
    public async Task<ActionResult<BudgetDto>> Return(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await budgets.ReturnAsync(code, request, cancellationToken));

    [RequirePermission("fin.budgets.view")]

    [HttpGet("{code}/vs-actual")]
    public async Task<ActionResult<BudgetVsActualDto>> VsActual(string code, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken cancellationToken) =>
        Respond(await budgets.VsActualAsync(code, from, to, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
