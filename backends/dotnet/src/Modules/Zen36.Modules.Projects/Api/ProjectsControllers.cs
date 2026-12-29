using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Projects.Application;
using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Api;

public abstract class PrjControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);

    protected ActionResult Done(Result result) => result.IsSuccess ? NoContent() : ToProblem(result.Error);
}

/// <summary>Projects with tasks, team rates, milestones, costs and billing.</summary>
[Route("prj/projects")]
public sealed class ProjectsController(ProjectService projects) : PrjControllerBase
{
    [HttpGet]
    [RequirePermission("prj.projects.view")]
    public async Task<ActionResult<IReadOnlyList<ProjectSummaryDto>>> List([FromQuery] ProjectStatus? status, [FromQuery] string? manager, CancellationToken ct) =>
        Ok(await projects.ListAsync(status, manager, ct));

    [HttpPost]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> Create(CreateProjectRequest request, CancellationToken ct) => Created(await projects.CreateAsync(request, ct));

    [HttpGet("{code}")]
    [RequirePermission("prj.projects.view")]
    public async Task<ActionResult<ProjectDto>> Get(string code, CancellationToken ct) => Respond(await projects.GetAsync(code, ct));

    [HttpPut("{code}")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> Update(string code, UpdateProjectRequest request, CancellationToken ct) => Respond(await projects.UpdateAsync(code, request, ct));

    /// <summary>Active, OnHold, Completed (no time waiting for approval) or Closed (from Completed, nothing left to bill; final).</summary>
    [HttpPost("{code}/status")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> Status(string code, [FromQuery] ProjectStatus status, CancellationToken ct) => Respond(await projects.SetStatusAsync(code, status, ct));

    [HttpPost("{code}/tasks")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> AddTask(string code, TaskRequest request, CancellationToken ct) => Respond(await projects.AddTaskAsync(code, request, ct));

    [HttpPut("{code}/tasks/{task}")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> UpdateTask(string code, string task, UpdateTaskRequest request, CancellationToken ct) =>
        Respond(await projects.UpdateTaskAsync(code, task, request, ct));

    /// <summary>Adds a person to the team or changes their hourly cost and bill rates.</summary>
    [HttpPut("{code}/members")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> Member(string code, MemberRequest request, CancellationToken ct) => Respond(await projects.SetMemberAsync(code, request, ct));

    [HttpPost("{code}/milestones")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> AddMilestone(string code, MilestoneRequest request, CancellationToken ct) => Respond(await projects.AddMilestoneAsync(code, request, ct));

    /// <summary>Corrects a milestone that is not reached yet.</summary>
    [HttpPut("{code}/milestones/{id:guid}")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> UpdateMilestone(string code, Guid id, MilestoneRequest request, CancellationToken ct) =>
        Respond(await projects.UpdateMilestoneAsync(code, id, request, ct));

    [HttpPost("{code}/milestones/{id:guid}/reach")]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectDto>> Reach(string code, Guid id, CancellationToken ct) => Respond(await projects.ReachMilestoneAsync(code, id, ct));

    [HttpPost("{code}/milestones/{id:guid}/invoice")]
    [RequirePermission("prj.billing")]
    public async Task<ActionResult<ProjectInvoiceDto>> InvoiceMilestone(string code, Guid id, CancellationToken ct) => Respond(await projects.InvoiceMilestoneAsync(code, id, ct));

    [HttpGet("{code}/costs")]
    [RequirePermission("prj.projects.view")]
    public async Task<ActionResult<IReadOnlyList<ProjectCostDto>>> Costs(string code, CancellationToken ct) => Respond(await projects.CostsAsync(code, ct));

    [HttpPost("{code}/costs")]
    [RequirePermission("prj.costs.manage")]
    public async Task<ActionResult<ProjectCostDto>> AddCost(string code, CostRequest request, CancellationToken ct) => Created(await projects.AddCostAsync(code, request, ct));

    [HttpDelete("{code}/costs/{id:guid}")]
    [RequirePermission("prj.costs.manage")]
    public async Task<ActionResult> DeleteCost(string code, Guid id, CancellationToken ct) => Done(await projects.DeleteCostAsync(code, id, ct));

    [HttpGet("{code}/invoices")]
    [RequirePermission("prj.projects.view")]
    public async Task<ActionResult<IReadOnlyList<ProjectInvoiceDto>>> Invoices(string code, CancellationToken ct) => Respond(await projects.InvoicesAsync(code, ct));

    /// <summary>After finance rejected the invoice: what it billed can be billed again.</summary>
    [HttpPost("{code}/invoices/{sequence:int}/free")]
    [RequirePermission("prj.billing")]
    public async Task<ActionResult<ProjectInvoiceDto>> FreeInvoice(string code, int sequence, CancellationToken ct) => Respond(await projects.FreeInvoiceAsync(code, sequence, ct));

    /// <summary>Invoices approved billable time and billable costs up to a date through AR. Safe to retry.</summary>
    [HttpPost("{code}/bill")]
    [RequirePermission("prj.billing")]
    public async Task<ActionResult<ProjectInvoiceDto>> Bill(string code, BillProjectRequest request, CancellationToken ct) => Respond(await projects.BillAsync(code, request, ct));
}

/// <summary>What the project forms offer: names only.</summary>
[Route("prj/choices")]
public sealed class ProjectChoicesController(ProjectChoicesService choices) : PrjControllerBase
{
    [HttpGet]
    [RequirePermission("prj.projects.manage")]
    public async Task<ActionResult<ProjectChoicesDto>> Get(CancellationToken ct) => Ok(await choices.GetAsync(ct));
}

/// <summary>What can be billed, for whoever bills without seeing the projects themselves.</summary>
[Route("prj/billing")]
public sealed class ProjectBillingController(ProjectService projects) : PrjControllerBase
{
    [HttpGet]
    [RequirePermission("prj.billing")]
    public async Task<ActionResult<IReadOnlyList<BillingSummaryDto>>> List(CancellationToken ct) => Ok(await projects.BillingListAsync(ct));

    /// <summary>What billing up to a date (default today) would invoice, and the invoices so far.</summary>
    [HttpGet("{code}")]
    [RequirePermission("prj.billing")]
    public async Task<ActionResult<ProjectBillingDto>> Get(string code, [FromQuery] DateOnly? upTo, CancellationToken ct) => Respond(await projects.BillingAsync(code, upTo, ct));
}

/// <summary>Timesheets: log, submit, approve (project manager or approver, never one's own), reject, delete drafts.</summary>
[Route("prj/time")]
public sealed class TimeController(ProjectService projects) : PrjControllerBase
{
    /// <summary>The projects the signed-in user may log time on now, with their open tasks.</summary>
    [HttpGet("projects")]
    [RequirePermission("prj.time.log")]
    public async Task<ActionResult<IReadOnlyList<TimeProjectDto>>> Projects(CancellationToken ct) => Ok(await projects.TimeProjectsAsync(ct));

    /// <summary>One's own time, and everyone's on projects one manages, approves or may open.</summary>
    [HttpGet]
    [RequirePermission("prj.time.log", "prj.time.approve")]
    public async Task<ActionResult<IReadOnlyList<TimeEntryDto>>> List([FromQuery] string? project, [FromQuery] string? person, [FromQuery] TimeStatus? status,
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Ok(await projects.TimeAsync(project, person, status, from, to, ct));

    [HttpPost]
    [RequirePermission("prj.time.log")]
    public async Task<ActionResult<TimeEntryDto>> Log(LogTimeRequest request, CancellationToken ct) => Created(await projects.LogTimeAsync(request, ct));

    [HttpPost("{id:guid}/submit")]
    [RequirePermission("prj.time.log")]
    public async Task<ActionResult<TimeEntryDto>> Submit(Guid id, CancellationToken ct) => Respond(await projects.SubmitTimeAsync(id, ct));

    [HttpPost("{id:guid}/approve")]
    [RequirePermission("prj.time.log", "prj.time.approve")]
    public async Task<ActionResult<TimeEntryDto>> Approve(Guid id, CancellationToken ct) => Respond(await projects.ApproveTimeAsync(id, ct));

    [HttpPost("{id:guid}/reject")]
    [RequirePermission("prj.time.log", "prj.time.approve")]
    public async Task<ActionResult<TimeEntryDto>> Reject(Guid id, RejectTimeRequest request, CancellationToken ct) => Respond(await projects.RejectTimeAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [RequirePermission("prj.time.log")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken ct) => Done(await projects.DeleteTimeAsync(id, ct));
}
