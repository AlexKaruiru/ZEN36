using Zen36.Modules.Edms.Application.Dtos;
using Zen36.Modules.Edms.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Edms.Application.Interfaces;

public interface IEdmsRepository
{
    Task<IReadOnlyList<Folder>> ListFoldersAsync(CancellationToken cancellationToken);

    Task<Folder?> GetFolderAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> FolderExistsAsync(Guid? parentId, string name, CancellationToken cancellationToken);

    void Add(Folder folder);

    Task<IReadOnlyList<Document>> SearchAsync(DocumentSearch search, CancellationToken cancellationToken);

    Task<Document?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Document document);
}

public interface IEdmsUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key race (the change is discarded).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

/// <summary>Where file bytes live, addressed by SHA-256 (identical files are stored once; nothing is ever overwritten or deleted).</summary>
public interface IContentStore
{
    /// <summary>Streams the content in, hashing as it goes. Refuses (keeping nothing) past <paramref name="maxBytes"/>.</summary>
    Task<Result<(string Sha256, long SizeBytes)>> SaveAsync(Stream content, long maxBytes, CancellationToken cancellationToken);

    /// <summary>Null when the file is missing.</summary>
    Task<Stream?> OpenAsync(string sha256, CancellationToken cancellationToken);
}

public interface IEdmsService
{
    Task<IReadOnlyList<FolderDto>> ListFoldersAsync(CancellationToken cancellationToken);

    Task<Result<FolderDto>> CreateFolderAsync(CreateFolderRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<DocumentDto>> SearchAsync(DocumentSearch search, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> UploadAsync(UploadDocumentRequest request, FileUpload file, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> AddVersionAsync(Guid id, string? comment, FileUpload file, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> UpdateAsync(Guid id, UpdateDocumentRequest request, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> LinkAsync(Guid id, LinkRequest request, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> UnlinkAsync(Guid id, Guid linkId, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> SetLegalHoldAsync(Guid id, LegalHoldRequest request, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> RetainAsync(Guid id, RetentionRequest request, CancellationToken cancellationToken);

    Task<Result<DocumentDto>> ArchiveAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Latest version when <paramref name="version"/> is null. The caller disposes the stream.</summary>
    Task<Result<DownloadDto>> DownloadAsync(Guid id, int? version, CancellationToken cancellationToken);
}
