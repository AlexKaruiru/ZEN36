using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Reporting.Application;
using Zen36.Modules.Reporting.Application.Services;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Reporting.Api.Controllers;

public abstract class ReportingControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>Catalogue and running. Each report needs its own permission (from its module); the list shows only those you may run.</summary>
[Route("rpt/reports")]
public sealed class ReportsController(IReportService reports) : ReportingControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<ReportDefinition>> List() => Ok(reports.Catalogue());

    [HttpGet("{code}")]
    public ActionResult<ReportDefinition> Get(string code) => Respond(reports.Get(code));

    /// <summary>Rows as JSON for the screen (first Reporting:PreviewRows rows). Nothing is stored.</summary>
    [HttpPost("{code}/run")]
    public async Task<ActionResult<ReportResultDto>> Run(string code, RunReportRequest request, CancellationToken cancellationToken) =>
        Respond(await reports.PreviewAsync(code, request, cancellationToken));

    /// <summary>Renders a file (csv, html) and stores it as a run; download with GET rpt/runs/{id}/file.</summary>
    [HttpPost("{code}/export")]
    public async Task<ActionResult<ReportRunDto>> Export(string code, ExportReportRequest request, CancellationToken cancellationToken) =>
        Created(await reports.ExportAsync(code, request, cancellationToken));
}

/// <summary>Your own runs; every run with rpt.runs.view_all.</summary>
[Route("rpt/runs")]
public sealed class ReportRunsController(IReportService reports) : ReportingControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReportRunDto>>> List([FromQuery] string? reportCode, [FromQuery] int? take, CancellationToken cancellationToken) =>
        Ok(await reports.ListRunsAsync(reportCode, take, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReportRunDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await reports.GetRunAsync(id, cancellationToken));

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> File(Guid id, CancellationToken cancellationToken)
    {
        var file = await reports.GetFileAsync(id, cancellationToken);
        return file.IsSuccess ? File(file.Value.Content, file.Value.ContentType, file.Value.FileName) : ToProblem(file.Error);
    }
}

[Route("rpt/schedules")]
public sealed class ReportSchedulesController(IReportService reports) : ReportingControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ScheduleDto>>> List(CancellationToken cancellationToken) => Ok(await reports.ListSchedulesAsync(cancellationToken));

    /// <summary>Runs for you, with your permissions at each run (losing the report permission makes the run fail).</summary>
    [RequirePermission(ReportService.ManageSchedules)]
    [HttpPost]
    public async Task<ActionResult<ScheduleDto>> Create(CreateScheduleRequest request, CancellationToken cancellationToken) =>
        Created(await reports.CreateScheduleAsync(request, cancellationToken));

    /// <summary>Only the owner. The next run follows the new timetable.</summary>
    [RequirePermission(ReportService.ManageSchedules)]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ScheduleDto>> Update(Guid id, UpdateScheduleRequest request, CancellationToken cancellationToken) =>
        Respond(await reports.UpdateScheduleAsync(id, request, cancellationToken));

    [RequirePermission(ReportService.ManageSchedules)]
    [HttpPost("{id:guid}/active")]
    public async Task<ActionResult<ScheduleDto>> SetActive(Guid id, SetScheduleActiveRequest request, CancellationToken cancellationToken) =>
        Respond(await reports.SetScheduleActiveAsync(id, request.IsActive, cancellationToken));
}
