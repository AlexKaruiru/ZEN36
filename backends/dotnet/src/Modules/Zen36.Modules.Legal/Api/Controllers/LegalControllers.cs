using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Legal.Application.Dtos;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Legal.Api.Controllers;

public abstract class LegalControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("legal/contracts")]
public sealed class ContractsController(ILegalService legal) : LegalControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ContractDto>>> List(CancellationToken cancellationToken) => Ok(await legal.ListContractsAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ContractDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await legal.GetContractAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ContractDto>> Create(CreateContractRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateContractAsync(request, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ContractDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await legal.ApproveContractAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ContractDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await legal.RejectContractAsync(id, request, cancellationToken));

    /// <summary>Extend the end date (to newEndDate, or by the renewal term). Kept as renewal history.</summary>
    [HttpPost("{id:guid}/renew")]
    public async Task<ActionResult<ContractDto>> Renew(Guid id, RenewContractRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.RenewContractAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/terminate")]
    public async Task<ActionResult<ContractDto>> Terminate(Guid id, TerminateContractRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.TerminateContractAsync(id, request, cancellationToken));
}

[Route("legal/cases")]
public sealed class CasesController(ILegalService legal) : LegalControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CaseDto>>> List([FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await legal.ListCasesAsync(openOnly, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CaseDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await legal.GetCaseAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CaseDto>> Create(CreateCaseRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateCaseAsync(request, cancellationToken));

    /// <summary>Record a hearing, filing or other step; nextActionOn shows in the reminders.</summary>
    [HttpPost("{id:guid}/events")]
    public async Task<ActionResult<CaseDto>> AddEvent(Guid id, AddCaseEventRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.AddCaseEventAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<CaseDto>> Close(Guid id, CloseCaseRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.CloseCaseAsync(id, request, cancellationToken));
}

[Route("legal/obligations")]
public sealed class ObligationsController(ILegalService legal) : LegalControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ObligationDto>>> List(CancellationToken cancellationToken) => Ok(await legal.ListObligationsAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ObligationDto>> Create(CreateObligationRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateObligationAsync(request, cancellationToken));

    /// <summary>Mark the current due date done; a recurring obligation moves to its next due date.</summary>
    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ObligationDto>> Complete(Guid id, CompleteObligationRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.CompleteObligationAsync(id, request, cancellationToken));
}

[Route("legal")]
public sealed class LegalFeesController(ILegalService legal) : LegalControllerBase
{
    [HttpGet("fees")]
    public async Task<ActionResult<IReadOnlyList<LegalFeeDto>>> ListFees([FromQuery] Guid? caseId, [FromQuery] Guid? contractId, CancellationToken cancellationToken) =>
        Ok(await legal.ListFeesAsync(caseId, contractId, cancellationToken));

    /// <summary>Book a lawyer's invoice for a case or contract as an AP bill (finance approves and pays it).</summary>
    [HttpPost("fees")]
    public async Task<ActionResult<LegalFeeDto>> CreateFee(CreateLegalFeeRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateFeeAsync(request, cancellationToken));

    /// <summary>Contract notice dates, obligation due dates and case next actions up to asOf + days (overdue included).</summary>
    [HttpGet("reminders")]
    public async Task<ActionResult<IReadOnlyList<ReminderDto>>> Reminders([FromQuery] DateOnly? asOf, [FromQuery] int? days, CancellationToken cancellationToken) =>
        Ok(await legal.RemindersAsync(asOf, days, cancellationToken));
}
