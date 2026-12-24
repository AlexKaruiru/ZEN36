using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Api.Controllers;

[Route("hr/accounts")]
public sealed class PayAccountsController(IHrSetupService setup) : ApiControllerBase
{
    /// <summary>Active GL accounts to choose from in pay items (names only), for users who may not see the ledger.</summary>
    [RequirePermission("hr.payroll.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayAccountDto>>> List(CancellationToken cancellationToken) => Ok(await setup.ListAccountsAsync(cancellationToken));
}

[Route("hr/pay-items")]
public sealed class PayItemsController(IHrSetupService setup) : ApiControllerBase
{
    [RequirePermission("hr.payroll.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayItemDto>>> List(CancellationToken cancellationToken) => Ok(await setup.ListPayItemsAsync(cancellationToken));

    [RequirePermission("hr.payroll.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<PayItemDto>> Get(string code, CancellationToken cancellationToken) => Respond(await setup.GetPayItemAsync(code, cancellationToken));

    [RequirePermission("hr.pay_items.edit")]

    [HttpPost]
    public async Task<ActionResult<PayItemDto>> Create(CreatePayItemRequest request, CancellationToken cancellationToken) =>
        Created(await setup.CreatePayItemAsync(request, cancellationToken));

    /// <summary>Name, order and accounts, from the next run on.</summary>
    [RequirePermission("hr.pay_items.edit")]
    [HttpPut("{code}")]
    public async Task<ActionResult<PayItemDto>> Update(string code, UpdatePayItemRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.UpdatePayItemAsync(code, request, cancellationToken));

    /// <summary>Add a rate version (statutory rate change) effective from a date. Earlier versions keep applying to earlier periods.</summary>
    [RequirePermission("hr.pay_items.edit")]
    [HttpPost("{code}/rates")]
    public async Task<ActionResult<PayItemDto>> AddRate(string code, AddPayItemRateRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.AddPayItemRateAsync(code, request, cancellationToken));

    [RequirePermission("hr.pay_items.edit")]

    [HttpPost("{code}/activate")]
    public async Task<ActionResult<PayItemDto>> Activate(string code, CancellationToken cancellationToken) => Respond(await setup.SetPayItemActiveAsync(code, true, cancellationToken));

    [RequirePermission("hr.pay_items.edit")]

    [HttpPost("{code}/deactivate")]
    public async Task<ActionResult<PayItemDto>> Deactivate(string code, CancellationToken cancellationToken) => Respond(await setup.SetPayItemActiveAsync(code, false, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    private ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("hr/employees")]
public sealed class EmployeesController(IHrSetupService setup, IPayrollService payroll) : ApiControllerBase
{
    [RequirePermission("hr.employees.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EmployeeDto>>> List(CancellationToken cancellationToken) => Ok(await setup.ListEmployeesAsync(cancellationToken));

    [RequirePermission("hr.employees.view")]

    [HttpGet("{code}")]
    public async Task<ActionResult<EmployeeDto>> Get(string code, CancellationToken cancellationToken) => Respond(await setup.GetEmployeeAsync(code, cancellationToken));

    [RequirePermission("hr.employees.edit")]

    [HttpPost]
    public async Task<ActionResult<EmployeeDto>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await setup.CreateEmployeeAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("hr.employees.edit")]

    [HttpPut("{code}")]
    public async Task<ActionResult<EmployeeDto>> Update(string code, UpdateEmployeeRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.UpdateEmployeeAsync(code, request, cancellationToken));

    /// <summary>The employee's payslips, newest first.</summary>
    [RequirePermission("hr.payroll.view")]
    [HttpGet("{code}/payslips")]
    public async Task<ActionResult<IReadOnlyList<EmployeePayslipDto>>> Payslips(string code, CancellationToken cancellationToken) =>
        Respond(await payroll.ListPayslipsAsync(code, cancellationToken));

    /// <summary>Replace the employee's own pay items (statutory items that apply to all are not assigned).</summary>
    [RequirePermission("hr.pay_items.edit")]
    [HttpPut("{code}/pay-items")]
    public async Task<ActionResult<EmployeeDto>> SetPayItems(string code, SetEmployeePayItemsRequest request, CancellationToken cancellationToken) =>
        Respond(await setup.SetEmployeePayItemsAsync(code, request, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}

[Route("hr/payroll-runs")]
public sealed class PayrollRunsController(IPayrollService payroll) : ApiControllerBase
{
    [RequirePermission("hr.payroll.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayrollRunDto>>> List(CancellationToken cancellationToken) => Ok(await payroll.ListAsync(cancellationToken));

    /// <summary>Calculate a month without saving anything.</summary>
    [RequirePermission("hr.payroll.view")]
    [HttpGet("preview")]
    public async Task<ActionResult<PayrollRunDto>> Preview([FromQuery] DateOnly period, [FromQuery] DateOnly payDate, CancellationToken cancellationToken) =>
        Respond(await payroll.PreviewAsync(new CreatePayrollRunRequest(period, payDate), cancellationToken));

    [RequirePermission("hr.payroll.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PayrollRunDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await payroll.GetAsync(id, cancellationToken));

    [RequirePermission("hr.payroll.run")]

    [HttpPost]
    public async Task<ActionResult<PayrollRunDto>> Create(CreatePayrollRunRequest request, CancellationToken cancellationToken)
    {
        var result = await payroll.CreateAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("hr.payroll.approve")]

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PayrollRunDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payroll.ApproveAsync(id, request, cancellationToken));

    [RequirePermission("hr.payroll.approve")]

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PayrollRunDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        Respond(await payroll.RejectAsync(id, request, cancellationToken));

    /// <summary>Retry posting an approved run the ledger refused earlier (see postingError).</summary>
    [RequirePermission("hr.payroll.run")]
    [HttpPost("{id:guid}/post")]
    public async Task<ActionResult<PayrollRunDto>> Post(Guid id, CancellationToken cancellationToken) => Respond(await payroll.PostAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
