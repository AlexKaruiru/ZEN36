using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Desk.Application;
using Zen36.Modules.Desk.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Desk.Api;

public abstract class DeskControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);

    protected ActionResult Done(Result result) => result.IsSuccess ? NoContent() : ToProblem(result.Error);
}

public sealed class TicketFileForm
{
    public IFormFile? File { get; set; }

    /// <summary>The user's own comment it goes with; none: the ticket itself.</summary>
    public Guid? CommentId { get; set; }
}

/// <summary>Tickets between staff. Each user sees those they are part of; all with desk.tickets.manage_all.</summary>
[Route("desk/tickets")]
[RequirePermission(TicketService.Use, TicketService.ManageAll)]
public sealed class StaffTicketsController(TicketService tickets) : DeskControllerBase
{
    /// <summary>More than Desk:MaxFileMegabytes can ever be; that one counts.</summary>
    private const long RequestCeiling = 100L * 1024 * 1024;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffTicketSummaryDto>>> List([FromQuery] bool withClosed, CancellationToken ct) => Ok(await tickets.ListAsync(withClosed, ct));

    [HttpPost]
    public async Task<ActionResult<StaffTicketDto>> Create(StaffTicketRequest request, CancellationToken ct) => Created(await tickets.CreateAsync(request, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<StaffTicketDto>> Get(Guid id, CancellationToken ct) => Respond(await tickets.GetAsync(id, ct));

    /// <summary>By whoever made it. Another severity gives new deadlines, counted from the start.</summary>
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<StaffTicketDto>> Edit(Guid id, StaffTicketRequest request, CancellationToken ct) => Respond(await tickets.EditAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken ct) => Done(await tickets.DeleteAsync(id, ct));

    [HttpPost("{id:guid}/assign")]
    public async Task<ActionResult<StaffTicketDto>> Assign(Guid id, AssignStaffTicketRequest request, CancellationToken ct) => Respond(await tickets.AssignAsync(id, request, ct));

    /// <summary>To one of the stages in its moves: starts, solves, opens again or closes it, by what the stage means.</summary>
    [HttpPost("{id:guid}/move")]
    public async Task<ActionResult<StaffTicketDto>> Move(Guid id, MoveStaffTicketRequest request, CancellationToken ct) => Respond(await tickets.MoveAsync(id, request, ct));

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<StaffTicketCommentDto>> Comment(Guid id, StaffTicketTextRequest request, CancellationToken ct) => Created(await tickets.CommentAsync(id, request.Text, ct));

    [HttpPost("{id:guid}/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestCeiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestCeiling)]
    public async Task<ActionResult<StaffTicketFileDto>> AddFile(Guid id, [FromForm] TicketFileForm form, CancellationToken ct)
    {
        if (form.File is null)
        {
            return ToProblem(DeskErrors.Invalid("Choose a file."));
        }

        await using var content = form.File.OpenReadStream();
        return Created(await tickets.AddFileAsync(id, form.CommentId, form.File.FileName, form.File.ContentType, content, ct));
    }

    [HttpGet("{id:guid}/files/{fileId:guid}")]
    public async Task<IActionResult> File(Guid id, Guid fileId, CancellationToken ct)
    {
        var found = await tickets.OpenFileAsync(id, fileId, ct);
        return found.IsSuccess ? File(found.Value.Content, found.Value.File.ContentType, found.Value.File.FileName) : ToProblem(found.Error);
    }

    [HttpDelete("{id:guid}/files/{fileId:guid}")]
    public async Task<ActionResult> RemoveFile(Guid id, Guid fileId, CancellationToken ct) => Done(await tickets.RemoveFileAsync(id, fileId, ct));
}

/// <summary>What tickets are about, how severe they can be, and when people work.</summary>
[Route("desk")]
public sealed class DeskSetupController(DeskSetupService setup) : DeskControllerBase
{
    private const string Manage = "desk.setup.manage";

    [HttpGet("choices")]
    [RequirePermission(TicketService.Use, TicketService.ManageAll, Manage)]
    public async Task<ActionResult<DeskChoicesDto>> Choices(CancellationToken ct) => Ok(await setup.ChoicesAsync(ct));

    [HttpGet("categories")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<IReadOnlyList<DeskCategoryDto>>> Categories(CancellationToken ct) => Ok(await setup.CategoriesAsync(ct));

    [HttpPost("categories")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<DeskCategoryDto>> AddCategory(DeskCategoryRequest request, CancellationToken ct) => Created(await setup.SaveCategoryAsync(null, request, ct));

    [HttpPut("categories/{id:guid}")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<DeskCategoryDto>> ChangeCategory(Guid id, DeskCategoryRequest request, CancellationToken ct) => Respond(await setup.SaveCategoryAsync(id, request, ct));

    [HttpGet("stages")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<IReadOnlyList<TicketStageDto>>> Stages(CancellationToken ct) => Ok(await setup.StagesAsync(ct));

    [HttpPut("stages")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<List<TicketStageDto>>> SetStages(IReadOnlyList<TicketStageRequest> request, CancellationToken ct) => Respond(await setup.SetStagesAsync(request, ct));

    [HttpPut("severities/{severity}")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<SeverityLevelDto>> ChangeSeverity(Severity severity, SeverityLevelRequest request, CancellationToken ct) => Respond(await setup.SetSeverityAsync(severity, request, ct));

    [HttpGet("working-hours")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<WorkingHoursDto>> WorkingHours(CancellationToken ct) => Ok(await setup.WorkingHoursAsync(ct));

    [HttpPut("working-hours")]
    [RequirePermission(Manage)]
    public async Task<ActionResult<WorkingHoursDto>> SetWorkingHours(WorkingHoursRequest request, CancellationToken ct) => Respond(await setup.SetWorkingHoursAsync(request, ct));
}

[Route("desk/performance")]
public sealed class DeskPerformanceController(DeskPerformanceService performance) : DeskControllerBase
{
    /// <summary>Tickets solved between two days, per person, best first.</summary>
    [HttpGet]
    [RequirePermission(DeskPerformanceService.Permission)]
    public async Task<ActionResult<IReadOnlyList<StaffPerformanceDto>>> Rank([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Respond(await performance.RankAsync(from, to, ct));
}
