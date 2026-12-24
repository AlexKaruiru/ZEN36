using Zen36.Modules.Edms.Domain;

namespace Zen36.Modules.Edms.Application.Dtos;

public sealed record CreateFolderRequest(string Name, Guid? ParentId);

public sealed record FolderDto(Guid Id, Guid? ParentId, string Name, string Path);

/// <summary>Metadata sent with the file (multipart form fields). Link: the record it is attached to at once.</summary>
public sealed record UploadDocumentRequest(string Title, Guid? FolderId, string? Category, IReadOnlyList<string>? Tags, DateOnly? RetainUntil, string? Comment, LinkRequest? Link = null);

/// <summary>FolderId null: in no folder.</summary>
public sealed record UpdateDocumentRequest(string Title, string? Category, IReadOnlyList<string>? Tags, Guid? FolderId = null);

public sealed record LinkRequest(string Module, string RecordType, string RecordId);

public sealed record LegalHoldRequest(bool Hold);

public sealed record RetentionRequest(DateOnly RetainUntil);

public sealed record DocumentSearch(Guid? FolderId, string? Module, string? RecordType, string? RecordId, string? Text, string? Tag, bool IncludeArchived);

/// <summary>An upload as the API received it; the service streams it into the content store.</summary>
public sealed record FileUpload(Stream Content, string FileName, string? ContentType);

public sealed record DocumentVersionDto(int VersionNo, string FileName, string ContentType, long SizeBytes, string Sha256, string? Comment, string CreatedBy, DateTimeOffset CreatedAt);

public sealed record DocumentLinkDto(Guid Id, string Module, string RecordType, string RecordId);

public sealed record DocumentDto(
    Guid Id, string Number, string Title, Guid? FolderId, string? Category, IReadOnlyList<string> Tags, DateOnly? RetainUntil, bool LegalHold,
    DateTimeOffset? ArchivedAt, int CurrentVersion, string CreatedBy, DateTimeOffset CreatedAt, IReadOnlyList<DocumentVersionDto> Versions,
    IReadOnlyList<DocumentLinkDto> Links);

public sealed record DownloadDto(Stream Content, string FileName, string ContentType);

internal static class EdmsMappings
{
    public static FolderDto ToDto(this Folder f) => new(f.Id, f.ParentId, f.Name, f.Path);

    public static DocumentDto ToDto(this Document d) => new(
        d.Id, d.Number, d.Title, d.FolderId, d.Category, d.Tags, d.RetainUntil, d.LegalHold, d.ArchivedAt, d.CurrentVersion, d.CreatedBy, d.CreatedAt,
        d.Versions.OrderByDescending(v => v.VersionNo).Select(v => new DocumentVersionDto(v.VersionNo, v.FileName, v.ContentType, v.SizeBytes, v.Sha256, v.Comment, v.CreatedBy, v.CreatedAt)).ToList(),
        d.Links.Select(l => new DocumentLinkDto(l.Id, l.Module, l.RecordType, l.RecordId)).ToList());
}
