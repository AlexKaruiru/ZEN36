using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Services;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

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

public sealed class ContractTemplateForm
{
    public string? Name { get; set; }

    public IFormFile? File { get; set; }
}

public sealed class SignedCopyForm
{
    public IFormFile? File { get; set; }
}

/// <summary>Contract templates and signed copies.</summary>
[Route("hr")]
public sealed class ContractFilesController(ContractFileService files) : HrControllerBase
{
    /// <summary>A little more than a file may be: the service says so in words.</summary>
    private const long RequestCeiling = ContractFile.MaxBytes + (5 * 1024 * 1024);

    [RequirePermission("hr.employees.view")]
    [HttpGet("contract-templates")]
    public async Task<ActionResult<IReadOnlyList<ContractFileDto>>> Templates(CancellationToken ct) => Ok(await files.TemplatesAsync(ct));

    [RequirePermission("hr.employees.edit")]
    [HttpPost("contract-templates")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestCeiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestCeiling)]
    public async Task<ActionResult<ContractFileDto>> AddTemplate([FromForm] ContractTemplateForm form, CancellationToken ct)
    {
        if (form.File is null)
        {
            return ToProblem(NoFile);
        }

        await using var content = form.File.OpenReadStream();
        return Created(await files.AddTemplateAsync(form.Name, form.File.FileName, form.File.ContentType, content, ct));
    }

    [RequirePermission("hr.employees.edit")]
    [HttpPost("contracts/{id:guid}/files")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestCeiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestCeiling)]
    public async Task<ActionResult<ContractFileDto>> AddSignedCopy(Guid id, [FromForm] SignedCopyForm form, CancellationToken ct)
    {
        if (form.File is null)
        {
            return ToProblem(NoFile);
        }

        await using var content = form.File.OpenReadStream();
        return Created(await files.AddToContractAsync(id, form.File.FileName, form.File.ContentType, content, ct));
    }

    /// <summary>Always as a download: nothing uploaded runs in the browser.</summary>
    [RequirePermission("hr.employees.view")]
    [HttpGet("contract-files/{id:guid}")]
    public async Task<IActionResult> File(Guid id, CancellationToken ct)
    {
        var found = await files.OpenAsync(id, ct);
        return found.IsSuccess ? File(found.Value.Content, found.Value.File.ContentType, found.Value.File.FileName) : ToProblem(found.Error);
    }

    [RequirePermission("hr.employees.edit")]
    [HttpDelete("contract-files/{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var removed = await files.RemoveAsync(id, ct);
        return removed.IsSuccess ? NoContent() : ToProblem(removed.Error);
    }

    private static Error NoFile => HrErrors.Invalid("Choose a file.");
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
