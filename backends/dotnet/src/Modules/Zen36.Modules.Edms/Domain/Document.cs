using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Edms.Domain;

public static class EdmsErrors
{
    public static readonly Error NameInvalid = Error.Validation("edms.name_invalid", "Names and titles are 1 to 200 characters, with no / or \\ in folder names.");

    public static readonly Error MetadataInvalid = Error.Validation(
        "edms.metadata_invalid", "Category max 50; up to 20 tags of 1 to 50 characters; file name 1 to 255 characters; comment max 500.");

    public static readonly Error FileEmpty = Error.Validation("edms.file_empty", "The file is empty.");

    public static readonly Error LinkInvalid = Error.Validation(
        "edms.link_invalid", "Module is a licence code (1 to 20 lower-case letters, digits or '.'), record type max 50, record id 1 to 100 characters.");

    public static Error FileTooLarge(long max) => Error.Validation("edms.file_too_large", $"The file is larger than the {max / (1024 * 1024)} MB limit.");

    public static Error FileTypeNotAllowed(string extension) => Error.Validation("edms.file_type_not_allowed", $"Files of type '{extension}' are not allowed.");

    public static Error FolderNotFound(Guid id) => Error.NotFound("edms.folder_not_found", $"Folder {id} was not found.");

    public static Error FolderExists(string name) => Error.Conflict("edms.folder_exists", $"A folder named '{name}' already exists here.");

    public static Error DocumentNotFound(Guid id) => Error.NotFound("edms.document_not_found", $"Document {id} was not found.");

    public static Error VersionNotFound(string number, int version) => Error.NotFound("edms.version_not_found", $"{number} has no version {version}.");

    public static readonly Error StorageNotSet = Error.Rule("edms.storage_not_set", "Set Edms:StoragePath (a folder outside the web root) before uploading.");

    public static Error ContentMissing(string number, int version) =>
        Error.Rule("edms.content_missing", $"The stored file for {number} version {version} is missing.");

    public static Error Archived(string number) => Error.Rule("edms.archived", $"{number} is archived.");

    public static Error UnderLegalHold(string number) => Error.Rule("edms.legal_hold", $"{number} is under legal hold.");

    public static Error Retained(string number, DateOnly until) => Error.Rule("edms.retained", $"{number} must be kept until {until:yyyy-MM-dd}.");

    public static Error RetentionShortened(string number, DateOnly until) =>
        Error.Rule("edms.retention_shortened", $"{number} is already kept until {until:yyyy-MM-dd}; retention can only be extended.");

    public static Error LinkNotFound(Guid id) => Error.NotFound("edms.link_not_found", $"Link {id} was not found.");
}

/// <summary>A folder in the document tree. <see cref="Path"/> is kept for listing and breadcrumbs.</summary>
public sealed class Folder : AuditableEntity
{
    private Folder() { } // EF Core

    public Guid? ParentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>"/Finance/Invoices" style, max 1000.</summary>
    public string Path { get; private set; } = string.Empty;

    public static Result<Folder> Create(string name, Folder? parent)
    {
        var clean = name?.Trim() ?? string.Empty;
        var path = $"{parent?.Path}/{clean}";
        if (clean.Length is 0 or > 200 || clean.Contains('/') || clean.Contains('\\') || path.Length > 1000)
        {
            return EdmsErrors.NameInvalid;
        }

        return new Folder { ParentId = parent?.Id, Name = clean, Path = path };
    }
}

/// <summary>
/// A document: metadata plus versions (each version is an immutable file, stored by its SHA-256). Nothing is ever
/// deleted: archiving hides a document, and is refused while it is under legal hold or inside its retention period.
/// </summary>
// Not yet: OCR and full-text search, e-signature, check-out/locking, per-folder permissions, retention by category.
public sealed partial class Document : AuditableEntity
{
    public const int MaxTags = 20;

    private readonly List<DocumentVersion> _versions = [];
    private readonly List<DocumentLink> _links = [];

    private Document() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public Guid? FolderId { get; private set; }

    public string? Category { get; private set; }

    public List<string> Tags { get; private set; } = [];

    public DateOnly? RetainUntil { get; private set; }

    public bool LegalHold { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public int CurrentVersion { get; private set; }

    public IReadOnlyList<DocumentVersion> Versions => _versions;

    public IReadOnlyList<DocumentLink> Links => _links;

    public DocumentVersion? Version(int versionNo) => _versions.FirstOrDefault(v => v.VersionNo == versionNo);

    public static Result<Document> Create(
        string number, string title, Folder? folder, string? category, IReadOnlyList<string>? tags, DateOnly? retainUntil, StoredFile file, string? comment)
    {
        var document = new Document { Number = number, FolderId = folder?.Id, RetainUntil = retainUntil };
        var meta = document.SetMetadata(title, category, tags);
        if (meta.IsFailure)
        {
            return meta.Error;
        }

        var added = document.AddVersion(file, comment);
        return added.IsFailure ? added.Error : document;
    }

    public Result SetMetadata(string title, string? category, IReadOnlyList<string>? tags)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
        {
            return EdmsErrors.NameInvalid;
        }

        var cleanTags = (tags ?? []).Select(t => t?.Trim().ToLowerInvariant() ?? string.Empty).Distinct().ToList();
        if (category?.Trim().Length > 50 || cleanTags.Count > MaxTags || cleanTags.Any(t => t.Length is 0 or > 50))
        {
            return EdmsErrors.MetadataInvalid;
        }

        Title = title.Trim();
        Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        Tags = cleanTags;
        return Result.Success();
    }

    /// <summary>Null: out of every folder.</summary>
    public void MoveTo(Folder? folder) => FolderId = folder?.Id;

    public Result AddVersion(StoredFile file, string? comment)
    {
        if (ArchivedAt is not null)
        {
            return EdmsErrors.Archived(Number);
        }

        if (file.SizeBytes <= 0)
        {
            return EdmsErrors.FileEmpty;
        }

        var name = System.IO.Path.GetFileName(file.FileName?.Trim() ?? string.Empty);
        if (name.Length is 0 or > 255 || comment?.Trim().Length > 500 || file.ContentType.Length > 100)
        {
            return EdmsErrors.MetadataInvalid;
        }

        CurrentVersion++;
        _versions.Add(new DocumentVersion(Id, CurrentVersion, name, file.ContentType, file.SizeBytes, file.Sha256, string.IsNullOrWhiteSpace(comment) ? null : comment.Trim()));
        return Result.Success();
    }

    public Result Link(string module, string recordType, string recordId)
    {
        var m = module?.Trim().ToLowerInvariant() ?? string.Empty;
        var t = recordType?.Trim() ?? string.Empty;
        var r = recordId?.Trim() ?? string.Empty;
        if (!ModulePattern().IsMatch(m) || t.Length is 0 or > 50 || r.Length is 0 or > 100)
        {
            return EdmsErrors.LinkInvalid;
        }

        if (!_links.Any(l => l.Module == m && l.RecordType == t && l.RecordId == r))
        {
            _links.Add(new DocumentLink(Id, m, t, r));
        }

        return Result.Success();
    }

    public Result Unlink(Guid linkId)
    {
        var link = _links.FirstOrDefault(l => l.Id == linkId);
        if (link is null)
        {
            return EdmsErrors.LinkNotFound(linkId);
        }

        _links.Remove(link);
        return Result.Success();
    }

    /// <summary>Retention can be set or extended, never shortened or removed.</summary>
    public Result Retain(DateOnly until)
    {
        if (RetainUntil is { } current && until < current)
        {
            return EdmsErrors.RetentionShortened(Number, current);
        }

        RetainUntil = until;
        return Result.Success();
    }

    public void SetLegalHold(bool hold) => LegalHold = hold;

    public Result Archive(DateOnly today, DateTimeOffset now)
    {
        if (ArchivedAt is not null)
        {
            return EdmsErrors.Archived(Number);
        }

        if (LegalHold)
        {
            return EdmsErrors.UnderLegalHold(Number);
        }

        if (RetainUntil is { } until && until >= today)
        {
            return EdmsErrors.Retained(Number, until);
        }

        ArchivedAt = now;
        return Result.Success();
    }

    [GeneratedRegex("^[a-z0-9.]{1,20}$")]
    private static partial Regex ModulePattern();
}

/// <summary>What the content store returns after saving a file.</summary>
public sealed record StoredFile(string FileName, string ContentType, long SizeBytes, string Sha256);

/// <summary>One immutable file. The bytes live in the content store under <see cref="Sha256"/> (identical files are stored once).</summary>
public sealed class DocumentVersion : AuditableEntity
{
    private DocumentVersion() { } // EF Core

    internal DocumentVersion(Guid documentId, int versionNo, string fileName, string contentType, long sizeBytes, string sha256, string? comment)
    {
        DocumentId = documentId;
        VersionNo = versionNo;
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        Comment = comment;
    }

    public Guid DocumentId { get; private set; }

    public int VersionNo { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    /// <summary>Lower-case hex.</summary>
    public string Sha256 { get; private set; } = string.Empty;

    public string? Comment { get; private set; }
}

/// <summary>Attaches a document to a record in any module (e.g. "proc", "proc.purchase_order", the order id).</summary>
public sealed class DocumentLink : AuditableEntity
{
    private DocumentLink() { } // EF Core

    internal DocumentLink(Guid documentId, string module, string recordType, string recordId)
    {
        DocumentId = documentId;
        Module = module;
        RecordType = recordType;
        RecordId = recordId;
    }

    public Guid DocumentId { get; private set; }

    public string Module { get; private set; } = string.Empty;

    public string RecordType { get; private set; } = string.Empty;

    public string RecordId { get; private set; } = string.Empty;
}
