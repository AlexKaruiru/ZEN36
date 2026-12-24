using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Edms.Application.Dtos;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Edms.Api.Controllers;

[Route("edms/folders")]
public sealed class FoldersController(IEdmsService edms) : ApiControllerBase
{
    [RequirePermission("edms.documents.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FolderDto>>> List(CancellationToken cancellationToken) => Ok(await edms.ListFoldersAsync(cancellationToken));

    [RequirePermission("edms.documents.manage")]

    [HttpPost]
    public async Task<ActionResult<FolderDto>> Create(CreateFolderRequest request, CancellationToken cancellationToken)
    {
        var result = await edms.CreateFolderAsync(request, cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }
}

/// <summary>Multipart form for an upload. The size limit that counts is Edms:MaxFileMegabytes (the request limit here is only a ceiling).</summary>
public sealed class UploadForm
{
    public IFormFile? File { get; set; }

    public string Title { get; set; } = string.Empty;

    public Guid? FolderId { get; set; }

    public string? Category { get; set; }

    public List<string>? Tags { get; set; }

    public DateOnly? RetainUntil { get; set; }

    public string? Comment { get; set; }

    /// <summary>With RecordType and RecordId: attach it to that record at once.</summary>
    public string? Module { get; set; }

    public string? RecordType { get; set; }

    public string? RecordId { get; set; }
}

public sealed class VersionForm
{
    public IFormFile? File { get; set; }

    public string? Comment { get; set; }
}

[Route("edms/documents")]
public sealed class DocumentsController(IEdmsService edms) : ApiControllerBase
{
    private const long RequestCeiling = 210L * 1024 * 1024;

    [RequirePermission("edms.documents.view")]

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DocumentDto>>> Search(
        [FromQuery] Guid? folderId, [FromQuery] string? module, [FromQuery] string? recordType, [FromQuery] string? recordId,
        [FromQuery] string? text, [FromQuery] string? tag, [FromQuery] bool includeArchived, CancellationToken cancellationToken) =>
        Ok(await edms.SearchAsync(new DocumentSearch(folderId, module?.Trim().ToLowerInvariant(), recordType?.Trim(), recordId?.Trim(), text, tag, includeArchived), cancellationToken));

    [RequirePermission("edms.documents.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DocumentDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await edms.GetAsync(id, cancellationToken));

    [RequirePermission("edms.documents.upload")]

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestCeiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestCeiling)]
    public async Task<ActionResult<DocumentDto>> Upload([FromForm] UploadForm form, CancellationToken cancellationToken)
    {
        if (form.File is null)
        {
            return ToProblem(EdmsErrors.FileEmpty);
        }

        await using var stream = form.File.OpenReadStream();
        var result = await edms.UploadAsync(
            new UploadDocumentRequest(form.Title, form.FolderId, form.Category, form.Tags, form.RetainUntil, form.Comment,
                string.IsNullOrWhiteSpace(form.Module) ? null : new LinkRequest(form.Module, form.RecordType ?? string.Empty, form.RecordId ?? string.Empty)),
            new FileUpload(stream, form.File.FileName, form.File.ContentType), cancellationToken);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
    }

    [RequirePermission("edms.documents.upload")]

    [HttpPost("{id:guid}/versions")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(RequestCeiling)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestCeiling)]
    public async Task<ActionResult<DocumentDto>> AddVersion(Guid id, [FromForm] VersionForm form, CancellationToken cancellationToken)
    {
        if (form.File is null)
        {
            return ToProblem(EdmsErrors.FileEmpty);
        }

        await using var stream = form.File.OpenReadStream();
        return Respond(await edms.AddVersionAsync(id, form.Comment, new FileUpload(stream, form.File.FileName, form.File.ContentType), cancellationToken));
    }

    /// <summary>The file of a version (latest when version is not given), as an attachment.</summary>
    [RequirePermission("edms.documents.view")]
    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Download(Guid id, [FromQuery] int? version, CancellationToken cancellationToken)
    {
        var result = await edms.DownloadAsync(id, version, cancellationToken);
        return result.IsSuccess ? File(result.Value.Content, result.Value.ContentType, result.Value.FileName) : ToProblem(result.Error);
    }

    [RequirePermission("edms.documents.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DocumentDto>> Update(Guid id, UpdateDocumentRequest request, CancellationToken cancellationToken) =>
        Respond(await edms.UpdateAsync(id, request, cancellationToken));

    /// <summary>Attach the document to a record in any module.</summary>
    [RequirePermission("edms.documents.manage")]
    [HttpPost("{id:guid}/links")]
    public async Task<ActionResult<DocumentDto>> Link(Guid id, LinkRequest request, CancellationToken cancellationToken) =>
        Respond(await edms.LinkAsync(id, request, cancellationToken));

    [RequirePermission("edms.documents.manage")]

    [HttpDelete("{id:guid}/links/{linkId:guid}")]
    public async Task<ActionResult<DocumentDto>> Unlink(Guid id, Guid linkId, CancellationToken cancellationToken) =>
        Respond(await edms.UnlinkAsync(id, linkId, cancellationToken));

    [RequirePermission("edms.legal_hold")]

    [HttpPost("{id:guid}/legal-hold")]
    public async Task<ActionResult<DocumentDto>> LegalHold(Guid id, LegalHoldRequest request, CancellationToken cancellationToken) =>
        Respond(await edms.SetLegalHoldAsync(id, request, cancellationToken));

    /// <summary>Set or extend (never shorten) how long the document must be kept.</summary>
    [RequirePermission("edms.documents.manage")]
    [HttpPost("{id:guid}/retention")]
    public async Task<ActionResult<DocumentDto>> Retain(Guid id, RetentionRequest request, CancellationToken cancellationToken) =>
        Respond(await edms.RetainAsync(id, request, cancellationToken));

    /// <summary>Hide the document (files are kept). Refused under legal hold or inside the retention period.</summary>
    [RequirePermission("edms.documents.manage")]
    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<DocumentDto>> Archive(Guid id, CancellationToken cancellationToken) => Respond(await edms.ArchiveAsync(id, cancellationToken));

    private ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);
}
