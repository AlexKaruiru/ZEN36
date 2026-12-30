using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Services;

namespace Zen36.Modules.Hr.Api.Controllers;

[Route("hr/contracts")]
public sealed class StaffContractsController(StaffContractService contracts) : HrControllerBase
{
    [RequirePermission("hr.employees.view")]
    [HttpGet]
    public async Task<ActionResult<StaffContractsDto>> List([FromQuery] string? employee, CancellationToken ct) => Ok(await contracts.ListAsync(employee, ct));

    /// <summary>The first contract, or the next one: a renewal or new terms.</summary>
    [RequirePermission("hr.employees.edit")]
    [HttpPost]
    public async Task<ActionResult<StaffContractDto>> Add(AddStaffContractRequest request, CancellationToken ct) => Created(await contracts.AddAsync(request, ct));

    [RequirePermission("hr.employees.edit")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StaffContractDto>> Change(Guid id, ChangeStaffContractRequest request, CancellationToken ct) => Respond(await contracts.ChangeAsync(id, request, ct));

    /// <summary>The probation is passed.</summary>
    [RequirePermission("hr.employees.edit")]
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<StaffContractDto>> Confirm(Guid id, ConfirmStaffContractRequest request, CancellationToken ct) => Respond(await contracts.ConfirmAsync(id, request, ct));

    /// <summary>Entered by mistake.</summary>
    [RequirePermission("hr.employees.edit")]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<StaffContractDto>> Cancel(Guid id, CancelRecordRequest request, CancellationToken ct) => Respond(await contracts.CancelAsync(id, request, ct));
}

[Route("hr/suspensions")]
public sealed class SuspensionsController(SuspensionService suspensions) : HrControllerBase
{
    [RequirePermission("hr.leaving.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SuspensionRowDto>>> List(CancellationToken ct) => Ok(await suspensions.ListAsync(ct));

    [RequirePermission("hr.leaving.view")]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SuspensionDto>> Get(Guid id, CancellationToken ct) => Respond(await suspensions.GetAsync(id, ct));

    [RequirePermission("hr.leaving.manage")]
    [HttpPost]
    public async Task<ActionResult<SuspensionDto>> Suspend(SuspendRequest request, CancellationToken ct) => Created(await suspensions.SuspendAsync(request, ct));

    [RequirePermission("hr.leaving.manage")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SuspensionDto>> Change(Guid id, ChangeSuspensionRequest request, CancellationToken ct) => Respond(await suspensions.ChangeAsync(id, request, ct));

    /// <summary>The last day of it, and what came out.</summary>
    [RequirePermission("hr.leaving.manage")]
    [HttpPost("{id:guid}/end")]
    public async Task<ActionResult<SuspensionDto>> End(Guid id, EndSuspensionRequest request, CancellationToken ct) => Respond(await suspensions.EndAsync(id, request, ct));

    /// <summary>Entered by mistake.</summary>
    [RequirePermission("hr.leaving.manage")]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<SuspensionDto>> Cancel(Guid id, CancelRecordRequest request, CancellationToken ct) => Respond(await suspensions.CancelAsync(id, request, ct));
}
