using Microsoft.Extensions.Options;
using Zen36.Modules.Edms.Application.Dtos;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Contracts;
using Zen36.Modules.Edms.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Edms.Application.Services;

/// <summary>
/// Documents and their files. The file goes into the content store first (outside the transaction); if the database
/// save then fails, the stored file is simply unreferenced (content-addressed, so a retry reuses it).
/// </summary>
// TODO(auth): document permissions (per folder / per linked record); downloads are not logged yet.
public sealed class EdmsService(
    IEdmsRepository store,
    IContentStore content,
    IEdmsUnitOfWork unitOfWork,
    IClock clock,
    IOptionsMonitor<EdmsOptions> options) : IEdmsService, IDocumentAttachments
{
    public async Task<IReadOnlyList<FolderDto>> ListFoldersAsync(CancellationToken cancellationToken) =>
        (await store.ListFoldersAsync(cancellationToken)).OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase).Select(f => f.ToDto()).ToList();

    public async Task<Result<FolderDto>> CreateFolderAsync(CreateFolderRequest request, CancellationToken cancellationToken)
    {
        Folder? parent = null;
        if (request.ParentId is { } parentId && (parent = await store.GetFolderAsync(parentId, cancellationToken)) is null)
        {
            return EdmsErrors.FolderNotFound(parentId);
        }

        var created = Folder.Create(request.Name, parent);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await store.FolderExistsAsync(parent?.Id, created.Value.Name, cancellationToken))
        {
            return EdmsErrors.FolderExists(created.Value.Name);
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? created.Value.ToDto() : EdmsErrors.FolderExists(created.Value.Name);
    }

    public async Task<IReadOnlyList<DocumentDto>> SearchAsync(DocumentSearch search, CancellationToken cancellationToken) =>
        (await store.SearchAsync(search, cancellationToken)).Select(d => d.ToDto()).ToList();

    public async Task<Result<DocumentDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetDocumentAsync(id, false, cancellationToken) is { } d ? d.ToDto() : EdmsErrors.DocumentNotFound(id);

    public async Task<Result<DocumentDto>> UploadAsync(UploadDocumentRequest request, FileUpload file, CancellationToken cancellationToken)
    {
        Folder? folder = null;
        if (request.FolderId is { } folderId && (folder = await store.GetFolderAsync(folderId, cancellationToken)) is null)
        {
            return EdmsErrors.FolderNotFound(folderId);
        }

        var stored = await StoreAsync(file, cancellationToken);
        if (stored.IsFailure)
        {
            return stored.Error;
        }

        return await unitOfWork.InTransactionAsync<DocumentDto>(async ct =>
        {
            var number = $"DOC-{await unitOfWork.NextNumberAsync("DOC", ct):D6}";
            var created = Document.Create(number, request.Title, folder, request.Category, request.Tags, request.RetainUntil, stored.Value, request.Comment);
            if (created.IsFailure)
            {
                return created.Error;
            }

            if (request.Link is { } link && created.Value.Link(link.Module, link.RecordType, link.RecordId) is { IsFailure: true } refused)
            {
                return refused.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto();
        }, cancellationToken);
    }

    public async Task<Result<DocumentDto>> AddVersionAsync(Guid id, string? comment, FileUpload file, CancellationToken cancellationToken)
    {
        if (await store.GetDocumentAsync(id, false, cancellationToken) is null)
        {
            return EdmsErrors.DocumentNotFound(id);
        }

        var stored = await StoreAsync(file, cancellationToken);
        return stored.IsFailure ? stored.Error : await WithLockedAsync(id, d => d.AddVersion(stored.Value, comment), cancellationToken);
    }

    public async Task<Result<DocumentDto>> UpdateAsync(Guid id, UpdateDocumentRequest request, CancellationToken cancellationToken)
    {
        Folder? folder = null;
        if (request.FolderId is { } folderId && (folder = await store.GetFolderAsync(folderId, cancellationToken)) is null)
        {
            return EdmsErrors.FolderNotFound(folderId);
        }

        return await WithLockedAsync(id, d =>
        {
            if (d.ArchivedAt is not null)
            {
                return EdmsErrors.Archived(d.Number);
            }

            d.MoveTo(folder);
            return d.SetMetadata(request.Title, request.Category, request.Tags);
        }, cancellationToken);
    }

    public Task<Result<DocumentDto>> LinkAsync(Guid id, LinkRequest request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, d => d.Link(request.Module, request.RecordType, request.RecordId), cancellationToken);

    public Task<Result<DocumentDto>> UnlinkAsync(Guid id, Guid linkId, CancellationToken cancellationToken) =>
        WithLockedAsync(id, d => d.Unlink(linkId), cancellationToken);

    public Task<Result<DocumentDto>> SetLegalHoldAsync(Guid id, LegalHoldRequest request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, d =>
        {
            d.SetLegalHold(request.Hold);
            return Result.Success();
        }, cancellationToken);

    public Task<Result<DocumentDto>> RetainAsync(Guid id, RetentionRequest request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, d => d.Retain(request.RetainUntil), cancellationToken);

    public Task<Result<DocumentDto>> ArchiveAsync(Guid id, CancellationToken cancellationToken) =>
        WithLockedAsync(id, d => d.Archive(DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), clock.UtcNow), cancellationToken);

    public async Task<Result<DownloadDto>> DownloadAsync(Guid id, int? version, CancellationToken cancellationToken)
    {
        var document = await store.GetDocumentAsync(id, false, cancellationToken);
        if (document is null)
        {
            return EdmsErrors.DocumentNotFound(id);
        }

        var wanted = version ?? document.CurrentVersion;
        var found = document.Version(wanted);
        if (found is null)
        {
            return EdmsErrors.VersionNotFound(document.Number, wanted);
        }

        var stream = await content.OpenAsync(found.Sha256, cancellationToken);
        return stream is null ? EdmsErrors.ContentMissing(document.Number, wanted) : new DownloadDto(stream, found.FileName, found.ContentType);
    }

    async Task<IReadOnlyList<AttachmentInfo>> IDocumentAttachments.ListAsync(string module, string recordType, string recordId, CancellationToken cancellationToken) =>
        (await store.SearchAsync(new DocumentSearch(null, module?.Trim().ToLowerInvariant(), recordType?.Trim(), recordId?.Trim(), null, null, false), cancellationToken))
            .Select(d => d.Version(d.CurrentVersion) is { } v ? new AttachmentInfo(d.Id, d.Number, d.Title, v.FileName, v.VersionNo, v.SizeBytes, v.ContentType) : null)
            .OfType<AttachmentInfo>().ToList();

    async Task<Result> IDocumentAttachments.LinkAsync(Guid documentId, string module, string recordType, string recordId, CancellationToken cancellationToken)
    {
        var linked = await LinkAsync(documentId, new LinkRequest(module, recordType, recordId), cancellationToken);
        return linked.IsFailure ? linked.Error : Result.Success();
    }

    private async Task<Result<StoredFile>> StoreAsync(FileUpload file, CancellationToken ct)
    {
        var settings = options.CurrentValue;
        if (string.IsNullOrWhiteSpace(settings.StoragePath))
        {
            return EdmsErrors.StorageNotSet;
        }

        var name = Path.GetFileName(file.FileName?.Trim() ?? string.Empty);
        if (name.Length is 0 or > 255)
        {
            return EdmsErrors.MetadataInvalid;
        }

        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (settings.BlockedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
            || (settings.AllowedExtensions.Length > 0 && !settings.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)))
        {
            return EdmsErrors.FileTypeNotAllowed(extension.Length == 0 ? "(none)" : extension);
        }

        var saved = await content.SaveAsync(file.Content, settings.MaxFileMegabytes * 1024L * 1024L, ct);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) || file.ContentType.Length > 100 ? "application/octet-stream" : file.ContentType.Trim();
        return new StoredFile(name, contentType, saved.Value.SizeBytes, saved.Value.Sha256);
    }

    private Task<Result<DocumentDto>> WithLockedAsync(Guid id, Func<Document, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<DocumentDto>(async ct =>
        {
            await unitOfWork.LockAsync<Document>([id], ct);
            var document = await store.GetDocumentAsync(id, true, ct);
            if (document is null)
            {
                return EdmsErrors.DocumentNotFound(id);
            }

            var done = change(document);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return document.ToDto();
        }, cancellationToken);
}
