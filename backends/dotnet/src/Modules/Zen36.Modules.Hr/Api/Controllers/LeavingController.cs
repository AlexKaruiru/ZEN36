using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Application.Services;

namespace Zen36.Modules.Hr.Api.Controllers;

[Route("hr/leaving")]
public sealed class LeavingController(LeavingService leaving, IPayrollService payroll) : HrControllerBase
{
    /// <summary>What everybody who leaves has to clear.</summary>
    [RequirePermission("hr.leaving.view", "hr.leaving.manage")]
    [HttpGet("setup")]
    public async Task<ActionResult<LeavingSetupDto>> Setup(CancellationToken ct) => Ok(await leaving.SetupAsync(ct));

    [RequirePermission("hr.leaving.manage")]
    [HttpPut("setup")]
    public async Task<ActionResult<LeavingSetupDto>> SetChecks(SetClearanceChecksRequest request, CancellationToken ct) => Respond(await leaving.SetChecksAsync(request, ct));

    [RequirePermission("hr.leaving.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeavingRowDto>>> List(CancellationToken ct) => Ok(await leaving.ListAsync(ct));

    /// <summary>Enters a notice; the employee gets the last day.</summary>
    [RequirePermission("hr.leaving.manage")]
    [HttpPost]
    public async Task<ActionResult<LeavingDto>> Enter(EnterNoticeRequest request, CancellationToken ct) => Created(await leaving.EnterAsync(request, ct));

    [RequirePermission("hr.leaving.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LeavingDto>> Get(Guid id, CancellationToken ct) => Respond(await leaving.GetAsync(id, ct));

    [RequirePermission("hr.leaving.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LeavingDto>> Change(Guid id, ChangeNoticeRequest request, CancellationToken ct) => Respond(await leaving.ChangeAsync(id, request, ct));

    /// <summary>They stay after all.</summary>
    [RequirePermission("hr.leaving.manage")]
    [HttpPost("{id:guid}/withdraw")]
    public async Task<ActionResult<LeavingDto>> Withdraw(Guid id, WithdrawNoticeRequest request, CancellationToken ct) => Respond(await leaving.WithdrawAsync(id, request, ct));

    [RequirePermission("hr.leaving.manage", "hr.leaving.clear")]
    [HttpPost("{id:guid}/items")]
    public async Task<ActionResult<LeavingDto>> AddItem(Guid id, ClearanceCheckDto request, CancellationToken ct) => Respond(await leaving.AddItemAsync(id, request, ct));

    [RequirePermission("hr.leaving.clear")]
    [HttpPut("{id:guid}/items/{itemId:guid}")]
    public async Task<ActionResult<LeavingDto>> Decide(Guid id, Guid itemId, DecideClearanceRequest request, CancellationToken ct) => Respond(await leaving.DecideAsync(id, itemId, request, ct));

    /// <summary>All is settled: what is due can be paid.</summary>
    [RequirePermission("hr.leaving.clear")]
    [HttpPost("{id:guid}/clear")]
    public async Task<ActionResult<LeavingDto>> Clear(Guid id, CancellationToken ct) => Respond(await leaving.ClearAsync(id, ct));

    /// <summary>One payroll run per month held, less what was not given back. Each waits for approval like every payroll.</summary>
    [RequirePermission("hr.payroll.run")]
    [HttpPost("{id:guid}/final-pay")]
    public async Task<ActionResult<LeavingDto>> FinalPay(Guid id, FinalPayRequest request, CancellationToken ct) => Respond(await payroll.FinalPayAsync(id, request, ct));
}
