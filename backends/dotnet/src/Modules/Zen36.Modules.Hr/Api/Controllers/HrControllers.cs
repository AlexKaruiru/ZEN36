using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Api.Controllers;

[Route("hr/pay-items")]
public sealed class PayItemsController(IHrSetupService setup) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayItemDto>>> List(CancellationToken cancellationToken) => Ok(await setup.ListPayItemsAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<PayItemDto>> Get(string code, CancellationToken cancellationToken) => Respond(await setup.GetPayItemAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<PayItemDto>> Create(CreatePayItemRequest request, CancellationToken cancellationToken) =>
        Created(await setup.CreatePayItemAsync(request, cancellationToken));

    /// <summary>Add a rate version (statutory rate change) effective from a date. Earlier versions keep applying to earlier periods.</summary>
    [HttpPost("{code}/rates")]
    public async Task<ActionResult<PayItemDto>> AddRate(string code, AddPayItemRateRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.AddPayItemRateAsync(code, request, cancellationToken));

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<PayItemDto>> Activate(string code, CancellationToken cancellationToken) => Respond(await setup.SetPayItemActiveAsync(code, true, cancellationToken));

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<PayItemDto>> Deactivate(string code, CancellationToken cancellationToken) => Respond(await setup.SetPayItemActiveAsync(code, false, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    private ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("hr/employees")]
public sealed class EmployeesController(IHrSetupService setup) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EmployeeDto>>> List(CancellationToken cancellationToken) => Ok(await setup.ListEmployeesAsync(cancellationToken));

    [HttpGet("{code}")]
    public async Task<ActionResult<EmployeeDto>> Get(string code, CancellationToken cancellationToken) => Respond(await setup.GetEmployeeAsync(code, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<EmployeeDto>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await setup.CreateEmployeeAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPut("{code}")]
    public async Task<ActionResult<EmployeeDto>> Update(string code, UpdateEmployeeRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.UpdateEmployeeAsync(code, request, cancellationToken));

    /// <summary>Replace the employee's own pay items (statutory items that apply to all are not assigned).</summary>
    [HttpPut("{code}/pay-items")]
    public async Task<ActionResult<EmployeeDto>> SetPayItems(string code, SetEmployeePayItemsRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.SetEmployeePayItemsAsync(code, request, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("hr/payroll-runs")]
public sealed class PayrollRunsController(IPayrollService payroll) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayrollRunDto>>> List(CancellationToken cancellationToken) => Ok(await payroll.ListAsync(cancellationToken));

    /// <summary>Calculate a month without saving anything.</summary>
    [HttpGet("preview")]
    public async Task<ActionResult<PayrollRunDto>> Preview([FromQuery] DateOnly period, [FromQuery] DateOnly payDate, CancellationToken cancellationToken) =>
        Respond(await payroll.PreviewAsync(new CreatePayrollRunRequest(period, payDate), cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PayrollRunDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await payroll.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<PayrollRunDto>> Create(CreatePayrollRunRequest request, CancellationToken cancellationToken)
    {
        var result = await payroll.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PayrollRunDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payroll.ApproveAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PayrollRunDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payroll.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry posting an approved run the ledger refused earlier (see postingError).</summary>
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<PayrollRunDto>> Post(Guid id, CancellationToken cancellationToken) => Respond(await payroll.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
