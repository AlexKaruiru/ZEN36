using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Legal.Application.Dtos;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Application.Services;
using Zen36.SharedKernel;

namespace Zen36.Modules.Legal.Api.Controllers;

public abstract class LegalControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("legal/choices")]
public sealed class LegalChoicesController(LegalChoicesService choices) : LegalControllerBase
{
    [RequirePermission("legal.contracts.manage", "legal.cases.manage", "legal.obligations.manage", "legal.fees.create")]
    [HttpGet]
    public async Task<ActionResult<LegalChoicesDto>> Get(CancellationToken cancellationToken) => Ok(await choices.GetAsync(cancellationToken));
}

[Route("legal/contracts")]
public sealed class ContractsController(ILegalService legal) : LegalControllerBase
{
    [RequirePermission("legal.contracts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ContractDto>>> List(CancellationToken cancellationToken) => Ok(await legal.ListContractsAsync(cancellationToken));

    [RequirePermission("legal.contracts.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ContractDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await legal.GetContractAsync(id, cancellationToken));

    [RequirePermission("legal.contracts.manage")]

    [HttpPost]
    public async Task<ActionResult<ContractDto>> Create(CreateContractRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateContractAsync(request, cancellationToken));

    /// <summary>Correct a contract that still waits for approval.</summary>
    [RequirePermission("legal.contracts.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ContractDto>> Update(Guid id, CreateContractRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.CorrectContractAsync(id, request, cancellationToken));

    [RequirePermission("legal.contracts.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ContractDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await legal.ApproveContractAsync(id, request, cancellationToken));

    [RequirePermission("legal.contracts.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ContractDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await legal.RejectContractAsync(id, request, cancellationToken));

    /// <summary>Extend the end date (to newEndDate, or by the renewal term). Kept as renewal history.</summary>
    [RequirePermission("legal.contracts.manage")]
    [HttpPost("{id:guid}/renew")]
    public async Task<ActionResult<ContractDto>> Renew(Guid id, RenewContractRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.RenewContractAsync(id, request, cancellationToken));

    [RequirePermission("legal.contracts.manage")]

    [HttpPost("{id:guid}/terminate")]
    public async Task<ActionResult<ContractDto>> Terminate(Guid id, TerminateContractRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.TerminateContractAsync(id, request, cancellationToken));
}

[Route("legal/cases")]
public sealed class CasesController(ILegalService legal) : LegalControllerBase
{
    [RequirePermission("legal.cases.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CaseDto>>> List([FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await legal.ListCasesAsync(openOnly, cancellationToken));

    [RequirePermission("legal.cases.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CaseDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await legal.GetCaseAsync(id, cancellationToken));

    [RequirePermission("legal.cases.manage")]

    [HttpPost]
    public async Task<ActionResult<CaseDto>> Create(CreateCaseRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateCaseAsync(request, cancellationToken));

    [RequirePermission("legal.cases.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CaseDto>> Update(Guid id, CreateCaseRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.UpdateCaseAsync(id, request, cancellationToken));

    /// <summary>Record a hearing, filing or other step; nextActionOn shows in the reminders.</summary>
    [RequirePermission("legal.cases.manage")]
    [HttpPost("{id:guid}/events")]
    public async Task<ActionResult<CaseDto>> AddEvent(Guid id, AddCaseEventRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.AddCaseEventAsync(id, request, cancellationToken));

    [RequirePermission("legal.cases.manage")]

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<CaseDto>> Close(Guid id, CloseCaseRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.CloseCaseAsync(id, request, cancellationToken));
}

[Route("legal/obligations")]
public sealed class ObligationsController(ILegalService legal) : LegalControllerBase
{
    [RequirePermission("legal.contracts.view", "legal.obligations.manage")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ObligationDto>>> List(CancellationToken cancellationToken) => Ok(await legal.ListObligationsAsync(cancellationToken));

    [RequirePermission("legal.obligations.manage")]

    [HttpPost]
    public async Task<ActionResult<ObligationDto>> Create(CreateObligationRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateObligationAsync(request, cancellationToken));

    [RequirePermission("legal.obligations.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ObligationDto>> Update(Guid id, UpdateObligationRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.UpdateObligationAsync(id, request, cancellationToken));

    /// <summary>Mark the current due date done; a recurring obligation moves to its next due date.</summary>
    [RequirePermission("legal.obligations.manage")]
    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ObligationDto>> Complete(Guid id, CompleteObligationRequest request, CancellationToken cancellationToken) =>
        Respond(await legal.CompleteObligationAsync(id, request, cancellationToken));
}

[Route("legal")]
public sealed class LegalFeesController(ILegalService legal) : LegalControllerBase
{
    /// <summary>Fees of cases only for who may see cases, fees of contracts for who may see contracts.</summary>
    [RequirePermission("legal.cases.view", "legal.contracts.view")]
    [HttpGet("fees")]
    public async Task<ActionResult<IReadOnlyList<LegalFeeDto>>> ListFees([FromQuery] Guid? caseId, [FromQuery] Guid? contractId, CancellationToken cancellationToken) =>
        Ok(await legal.ListFeesAsync(caseId, contractId, cancellationToken));

    /// <summary>Book a lawyer's invoice for a case or contract as an AP bill (finance approves and pays it).</summary>
    [RequirePermission("legal.fees.create")]
    [HttpPost("fees")]
    public async Task<ActionResult<LegalFeeDto>> CreateFee(CreateLegalFeeRequest request, CancellationToken cancellationToken) =>
        Created(await legal.CreateFeeAsync(request, cancellationToken));

    /// <summary>Contract notice dates, obligation due dates and case next actions up to asOf + days (overdue included).</summary>
    [RequirePermission("legal.contracts.view", "legal.cases.view", "legal.obligations.manage")]
    [HttpGet("reminders")]
    public async Task<ActionResult<IReadOnlyList<ReminderDto>>> Reminders([FromQuery] DateOnly? asOf, [FromQuery] int? days, CancellationToken cancellationToken) =>
        Ok(await legal.RemindersAsync(asOf, days, cancellationToken));
}
