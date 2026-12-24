using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Zen36.Modules.Edms;
using Zen36.Modules.Edms.Application.Dtos;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Application.Services;
using Zen36.Modules.Edms.Contracts;
using Zen36.Modules.Edms.Domain;
using Zen36.Modules.Edms.Infrastructure.Storage;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Edms;

/// <summary>
/// Documents with an in-memory store and the real file-system content store in a temp folder.
/// Real SQL, triggers and multipart uploads need PostgreSQL and the host (see TEST_LOG).
/// </summary>
public sealed class EdmsTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "zen36-edms-" + Guid.NewGuid().ToString("N"));
    private readonly Store store = new();
    private readonly Options options;
    private readonly Clock clock = new();

    public EdmsTests() => options = new Options(new EdmsOptions { StoragePath = root, MaxFileMegabytes = 1 });

    private static CancellationToken Ct => CancellationToken.None;

    private EdmsService Service => new(store, new FileSystemContentStore(options), store, clock, options);

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static FileUpload Text(string text, string name = "quote.pdf") => new(new MemoryStream(Encoding.UTF8.GetBytes(text)), name, "application/pdf");

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    [Fact]
    public async Task Upload_stores_the_file_by_hash_and_versions_add_up()
    {
        var folder = Ok(await Service.CreateFolderAsync(new("Procurement", null), Ct));
        var sub = Ok(await Service.CreateFolderAsync(new("Quotes", folder.Id), Ct));
        Assert.Equal("/Procurement/Quotes", sub.Path);
        Assert.Equal("edms.folder_exists", (await Service.CreateFolderAsync(new("quotes", folder.Id), Ct)).Error.Code);

        var doc = Ok(await Service.UploadAsync(new("Acme quote", sub.Id, "Quote", ["Acme", "acme", "2027"], null, "first"), Text("v1"), Ct));

        Assert.Equal("DOC-000001", doc.Number);
        Assert.Equal(["acme", "2027"], doc.Tags);
        var sha = Convert.ToHexStringLower(SHA256.HashData("v1"u8));
        Assert.Equal(sha, doc.Versions.Single().Sha256);
        Assert.True(File.Exists(Path.Combine(root, sha[..2], sha[2..4], sha)));

        var v2 = Ok(await Service.AddVersionAsync(doc.Id, "signed", Text("v2", "quote-signed.pdf"), Ct));
        Assert.Equal(2, v2.CurrentVersion);

        var latest = Ok(await Service.DownloadAsync(doc.Id, null, Ct));
        var first = Ok(await Service.DownloadAsync(doc.Id, 1, Ct));
        using (var reader = new StreamReader(latest.Content))
        {
            Assert.Equal("v2", await reader.ReadToEndAsync(Ct));
        }

        using (var reader = new StreamReader(first.Content))
        {
            Assert.Equal("v1", await reader.ReadToEndAsync(Ct));
        }

        Assert.Equal("quote-signed.pdf", latest.FileName);
        Assert.Equal("edms.version_not_found", (await Service.DownloadAsync(doc.Id, 3, Ct)).Error.Code);
    }

    [Fact]
    public async Task Same_bytes_are_stored_once_and_bad_files_are_refused()
    {
        var a = Ok(await Service.UploadAsync(new("A", null, null, null, null, null), Text("same"), Ct));
        var b = Ok(await Service.UploadAsync(new("B", null, null, null, null, null), Text("same", "copy.pdf"), Ct));
        Assert.Equal(a.Versions[0].Sha256, b.Versions[0].Sha256);
        Assert.Single(Directory.GetFiles(root, "*", SearchOption.AllDirectories));

        Assert.Equal("edms.file_type_not_allowed", (await Service.UploadAsync(new("X", null, null, null, null, null), Text("MZ", "tool.EXE"), Ct)).Error.Code);
        Assert.Equal("edms.file_empty", (await Service.UploadAsync(new("X", null, null, null, null, null), Text(string.Empty), Ct)).Error.Code);
        var big = new FileUpload(new MemoryStream(new byte[(1024 * 1024) + 1]), "big.pdf", null);
        Assert.Equal("edms.file_too_large", (await Service.UploadAsync(new("X", null, null, null, null, null), big, Ct)).Error.Code);
        Assert.Single(Directory.GetFiles(root, "*", SearchOption.AllDirectories)); // nothing left behind
        Assert.Equal(2, store.Documents.Count);

        options.CurrentValue.StoragePath = "";
        Assert.Equal(EdmsErrors.StorageNotSet, (await Service.UploadAsync(new("X", null, null, null, null, null), Text("x"), Ct)).Error);
    }

    [Fact]
    public async Task Other_modules_attach_and_list_through_the_contract()
    {
        var doc = Ok(await Service.UploadAsync(new("Delivery note", null, null, null, null, null), Text("dn"), Ct));
        IDocumentAttachments attachments = Service;
        var orderId = Guid.CreateVersion7().ToString();

        Assert.True((await attachments.LinkAsync(doc.Id, "PROC", "proc.purchase_order", orderId, Ct)).IsSuccess);
        Assert.True((await attachments.LinkAsync(doc.Id, "proc", "proc.purchase_order", orderId, Ct)).IsSuccess); // twice: no-op
        Assert.Equal("edms.link_invalid", (await attachments.LinkAsync(doc.Id, "Proc Module!", "x", "1", Ct)).Error.Code);

        var listed = Assert.Single(await attachments.ListAsync("proc", "proc.purchase_order", orderId, Ct));
        Assert.Equal(("DOC-000001", "quote.pdf", 1), (listed.Number, listed.FileName, listed.Version));
        Assert.Empty(await attachments.ListAsync("proc", "proc.purchase_order", "other", Ct));

        var linkId = Ok(await Service.GetAsync(doc.Id, Ct)).Links.Single().Id;
        Ok(await Service.UnlinkAsync(doc.Id, linkId, Ct));
        Assert.Empty(await attachments.ListAsync("proc", "proc.purchase_order", orderId, Ct));
    }

    [Fact]
    public async Task A_document_goes_onto_its_record_with_the_upload_and_moves_between_folders()
    {
        var doc = Ok(await Service.UploadAsync(new("Lease", null, null, null, null, null, new("legal", "legal.contract", "c1")), Text("l"), Ct));
        Assert.Equal(("legal", "c1"), (Assert.Single(doc.Links).Module, doc.Links[0].RecordId));
        Assert.Equal("edms.link_invalid", (await Service.UploadAsync(new("X", null, null, null, null, null, new("legal", "", "")), Text("x"), Ct)).Error.Code);

        var folder = Ok(await Service.CreateFolderAsync(new("Legal", null), Ct));
        Assert.Equal(folder.Id, Ok(await Service.UpdateAsync(doc.Id, new("Lease", "Lease", null, folder.Id), Ct)).FolderId);
        Assert.Equal("edms.folder_not_found", (await Service.UpdateAsync(doc.Id, new("Lease", null, null, Guid.NewGuid()), Ct)).Error.Code);
        Assert.Null(Ok(await Service.UpdateAsync(doc.Id, new("Lease", null, null), Ct)).FolderId);
    }

    [Fact]
    public async Task Legal_hold_and_retention_block_archiving_and_retention_only_grows()
    {
        var doc = Ok(await Service.UploadAsync(new("Contract", null, null, null, new(2030, 12, 31), null), Text("c"), Ct));

        Assert.Equal("edms.retained", (await Service.ArchiveAsync(doc.Id, Ct)).Error.Code);
        Assert.Equal("edms.retention_shortened", (await Service.RetainAsync(doc.Id, new(new(2029, 1, 1)), Ct)).Error.Code);
        Ok(await Service.RetainAsync(doc.Id, new(new(2031, 6, 30)), Ct));

        clock.Today = new DateOnly(2031, 7, 1);
        Ok(await Service.SetLegalHoldAsync(doc.Id, new(true), Ct));
        Assert.Equal("edms.legal_hold", (await Service.ArchiveAsync(doc.Id, Ct)).Error.Code);
        Ok(await Service.SetLegalHoldAsync(doc.Id, new(false), Ct));

        var archived = Ok(await Service.ArchiveAsync(doc.Id, Ct));
        Assert.NotNull(archived.ArchivedAt);
        Assert.Equal("edms.archived", (await Service.AddVersionAsync(doc.Id, null, Text("late"), Ct)).Error.Code);
        Assert.Equal("edms.archived", (await Service.UpdateAsync(doc.Id, new("Renamed", null, null), Ct)).Error.Code);
        Assert.Empty(await Service.SearchAsync(new(null, null, null, null, null, null, false), Ct));
        Assert.Single(await Service.SearchAsync(new(null, null, null, null, null, null, true), Ct));
    }

    private sealed class Store : IEdmsRepository, IEdmsUnitOfWork
    {
        private long counter;

        public List<Folder> Folders { get; } = [];

        public List<Document> Documents { get; } = [];

        public Task<IReadOnlyList<Folder>> ListFoldersAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Folder>>(Folders);

        public Task<Folder?> GetFolderAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Folders.SingleOrDefault(f => f.Id == id));

        public Task<bool> FolderExistsAsync(Guid? parentId, string name, CancellationToken cancellationToken) =>
            Task.FromResult(Folders.Any(f => f.ParentId == parentId && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)));

        public void Add(Folder folder) => Folders.Add(folder);

        public Task<IReadOnlyList<Document>> SearchAsync(DocumentSearch search, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Document>>(Documents
                .Where(d => search.IncludeArchived || d.ArchivedAt is null)
                .Where(d => search.Module is null || d.Links.Any(l => l.Module == search.Module && (search.RecordType == null || l.RecordType == search.RecordType) && (search.RecordId == null || l.RecordId == search.RecordId)))
                .ToList());

        public Task<Document?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Documents.SingleOrDefault(d => d.Id == id));

        public void Add(Document document) => Documents.Add(document);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var (saved, count) = (counter, Documents.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                counter = saved;
                Documents.RemoveRange(count, Documents.Count - count);
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken) => Task.FromResult(++counter);

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class Clock : IClock
    {
        public DateOnly Today { get; set; } = new(2027, 5, 10);

        public DateTimeOffset UtcNow => new(Today.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);
    }

    private sealed class Options(EdmsOptions value) : IOptionsMonitor<EdmsOptions>
    {
        public EdmsOptions CurrentValue { get; } = value;

        public EdmsOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<EdmsOptions, string?> listener) => null;
    }
}
