using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;

namespace Zen36.Modules.Ledger.Api.Controllers;

[Route("ledger/tax-codes")]
public sealed class TaxCodesController(ITaxCodeService taxCodes) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TaxCodeDto>>> List(CancellationToken cancellationToken) =>
        Ok(await taxCodes.ListAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<TaxCodeDto>> Get(string code, CancellationToken cancellationToken) =>
        Respond(await taxCodes.GetAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<TaxCodeDto>> Create(CreateTaxCodeRequest request, CancellationToken cancellationToken)
    {
        var result = await taxCodes.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<TaxCodeDto>> Update(string code, UpdateTaxCodeRequest request, CancellationToken cancellationToken) =>
        Respond(await taxCodes.UpdateAsync(code, request, cancellationToken));

    [HttpPost("{code}/approve")]
    public async Task<ActionResult<TaxCodeDto>> Approve(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await taxCodes.ApproveAsync(code, request, cancellationToken));

    [HttpPost("{code}/reject")]
    public async Task<ActionResult<TaxCodeDto>> Reject(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await taxCodes.RejectAsync(code, request, cancellationToken));

    [HttpPost("{code}/return")]
    public async Task<ActionResult<TaxCodeDto>> Return(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await taxCodes.ReturnAsync(code, request, cancellationToken));

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<TaxCodeDto>> Activate(string code, CancellationToken cancellationToken) =>
        Respond(await taxCodes.ActivateAsync(code, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<TaxCodeDto>> Deactivate(string code, CancellationToken cancellationToken) =>
        Respond(await taxCodes.DeactivateAsync(code, cancellationToken));

    [HttpPost("{code}/calculate")]
    public async Task<ActionResult<TaxCalculationDto>> Calculate(string code, CalculateTaxRequest request, CancellationToken cancellationToken) =>
        Respond(await taxCodes.CalculateAsync(code, request, cancellationToken));

    private ActionResult<T> Respond<T>(SharedKernel.Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
