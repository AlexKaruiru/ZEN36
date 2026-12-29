using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Services;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Api.Controllers;

public abstract class HrControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("hr/work-week")]
public sealed class WorkWeekController(WorkWeekService week) : HrControllerBase
{
    /// <summary>Working hours per day of the week, and the public holidays.</summary>
    [RequirePermission("hr.leave.request", "hr.leave.view", "hr.leave.manage", "hr.attendance.view", "hr.attendance.manage")]
    [HttpGet]
    public async Task<ActionResult<WorkWeekDto>> Get(CancellationToken ct) => Ok(await week.GetAsync(ct));

    /// <summary>All seven days and all holidays, as they shall be.</summary>
    [RequirePermission("hr.leave.manage", "hr.attendance.manage")]
    [HttpPut]
    public async Task<ActionResult<WorkWeekDto>> Set(WorkWeekDto request, CancellationToken ct) => Respond(await week.SetAsync(request, ct));
}

[Route("hr/leave")]
public sealed class LeaveController(LeaveService leave) : HrControllerBase
{
    [RequirePermission("hr.leave.view", "hr.leave.manage", "hr.leave.request")]
    [HttpGet("types")]
    public async Task<ActionResult<IReadOnlyList<LeaveTypeDto>>> Types(CancellationToken ct) => Ok(await leave.TypesAsync(ct));

    [RequirePermission("hr.leave.manage")]
    [HttpPost("types")]
    public async Task<ActionResult<LeaveTypeDto>> CreateType(CreateLeaveTypeRequest request, CancellationToken ct) => Created(await leave.CreateTypeAsync(request, ct));

    [RequirePermission("hr.leave.manage")]
    [HttpPut("types/{code}")]
    public async Task<ActionResult<LeaveTypeDto>> UpdateType(string code, UpdateLeaveTypeRequest request, CancellationToken ct) => Respond(await leave.UpdateTypeAsync(code, request, ct));

    /// <summary>How many days it would take: without rest days and holidays, unless the type counts them.</summary>
    [RequirePermission("hr.leave.request", "hr.leave.manage")]
    [HttpGet("days")]
    public async Task<ActionResult<LeaveDaysDto>> Days([FromQuery] string typeCode, [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] decimal portion = 1, CancellationToken ct = default) =>
        Respond(await leave.CountAsync(typeCode, from, to, portion, ct));

    /// <summary>The signed-in person's own year.</summary>
    [RequirePermission("hr.leave.request")]
    [HttpGet("mine")]
    public async Task<ActionResult<LeaveYearDto>> Mine([FromQuery] int year, CancellationToken ct) => Respond(await leave.MineAsync(year, ct));

    [RequirePermission("hr.leave.request")]
    [HttpPost("mine")]
    public async Task<ActionResult<LeaveRequestDto>> Ask(AskLeaveRequest request, CancellationToken ct) => Created(await leave.AskAsync(request, ct));

    /// <summary>Leave that falls on any day from..to (at most 400 days), latest first.</summary>
    [RequirePermission("hr.leave.view")]
    [HttpGet("requests")]
    public async Task<ActionResult<IReadOnlyList<LeaveRequestDto>>> List([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Respond(await leave.ListAsync(from, to, ct));

    /// <summary>HR enters it for somebody.</summary>
    [RequirePermission("hr.leave.manage")]
    [HttpPost("requests")]
    public async Task<ActionResult<LeaveRequestDto>> Enter(EnterLeaveRequest request, CancellationToken ct) => Created(await leave.EnterAsync(request, ct));

    /// <summary>One's own, or anybody's with hr.leave.view.</summary>
    [RequirePermission("hr.leave.view", "hr.leave.request")]
    [HttpGet("requests/{id:guid}")]
    public async Task<ActionResult<LeaveRequestDto>> Get(Guid id, CancellationToken ct) => Respond(await leave.GetAsync(id, ct));

    /// <summary>Not by whoever entered it, and never for oneself.</summary>
    [RequirePermission("hr.leave.approve")]
    [HttpPost("requests/{id:guid}/approve")]
    public async Task<ActionResult<LeaveRequestDto>> Approve(Guid id, ApprovalDecisionRequest? request, CancellationToken ct) => Respond(await leave.DecideAsync(id, true, request?.Remarks, ct));

    [RequirePermission("hr.leave.approve")]
    [HttpPost("requests/{id:guid}/reject")]
    public async Task<ActionResult<LeaveRequestDto>> Reject(Guid id, ApprovalDecisionRequest? request, CancellationToken ct) => Respond(await leave.DecideAsync(id, false, request?.Remarks, ct));

    /// <summary>One's own until it starts; HR any time. The days come back.</summary>
    [RequirePermission("hr.leave.request", "hr.leave.manage")]
    [HttpPost("requests/{id:guid}/cancel")]
    public async Task<ActionResult<LeaveRequestDto>> Cancel(Guid id, CancelLeaveRequest? request, CancellationToken ct) => Respond(await leave.CancelAsync(id, request?.Reason, ct));

    [RequirePermission("hr.leave.view")]
    [HttpGet("balances")]
    public async Task<ActionResult<IReadOnlyList<EmployeeLeaveDto>>> Balances([FromQuery] int year, CancellationToken ct) => Respond(await leave.BalancesAsync(year, ct));

    /// <summary>One employee's year: balances, what was changed by hand, and all leave.</summary>
    [RequirePermission("hr.leave.view")]
    [HttpGet("balances/{employeeCode}")]
    public async Task<ActionResult<LeaveYearDto>> Of(string employeeCode, [FromQuery] int year, CancellationToken ct) => Respond(await leave.OfAsync(employeeCode, year, ct));

    /// <summary>More or fewer days by hand: an opening balance or a correction.</summary>
    [RequirePermission("hr.leave.manage")]
    [HttpPost("adjustments")]
    public async Task<ActionResult<LeaveYearDto>> Adjust(AdjustLeaveRequest request, CancellationToken ct) => Respond(await leave.AdjustAsync(request, ct));

    /// <summary>What is left of a year goes to the next, up to what each type allows. Can be repeated.</summary>
    [RequirePermission("hr.leave.manage")]
    [HttpPost("carry-over/{year:int}")]
    public async Task<ActionResult<CarryOverResultDto>> CarryOver(int year, CancellationToken ct) => Respond(await leave.CarryOverAsync(year, ct));
}
