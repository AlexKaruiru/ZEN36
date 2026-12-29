using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zen36.Modules.Edms.Application.Dtos;
using Zen36.Modules.Edms.Application.Interfaces;
using Zen36.Modules.Edms.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Edms.Infrastructure.Repositories.Ef;

internal sealed class EfEdmsRepository(EdmsDbContext db) : IEdmsRepository
{
    public async Task<IReadOnlyList<Folder>> ListFoldersAsync(CancellationToken cancellationToken) =>
        await db.Folders.AsNoTracking().ToListAsync(cancellationToken);

    public Task<Folder?> GetFolderAsync(Guid id, CancellationToken cancellationToken) =>
        db.Folders.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

    public Task<bool> FolderExistsAsync(Guid? parentId, string name, CancellationToken cancellationToken) =>
        db.Folders.AnyAsync(f => f.ParentId == parentId && f.Name.ToLower() == name.ToLower(), cancellationToken);

    public void Add(Folder folder) => db.Folders.Add(folder);

    public async Task<IReadOnlyList<Document>> SearchAsync(DocumentSearch search, CancellationToken cancellationToken)
    {
        // SQL for the tag: EF cannot translate Contains on this list, and "@>" uses the index on tags.
        var tag = search.Tag?.Trim().ToLowerInvariant();
        var documents = string.IsNullOrEmpty(tag) ? db.Documents : db.Documents.FromSql($"SELECT * FROM edms.documents WHERE tags @> ARRAY[{tag}]::text[]");
        var query = documents.AsNoTracking().Include(d => d.Versions).Include(d => d.Links).AsSplitQuery();
        if (!search.IncludeArchived)
        {
            query = query.Where(d => d.ArchivedAt == null);
        }

        if (search.FolderId is { } folderId)
        {
            query = query.Where(d => d.FolderId == folderId);
        }

        if (!string.IsNullOrWhiteSpace(search.Module))
        {
            query = query.Where(d => d.Links.Any(l => l.Module == search.Module
                && (search.RecordType == null || l.RecordType == search.RecordType) && (search.RecordId == null || l.RecordId == search.RecordId)));
        }

        if (!string.IsNullOrWhiteSpace(search.Text))
        {
            var pattern = "%" + search.Text.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(d => EF.Functions.ILike(d.Title, pattern) || EF.Functions.ILike(d.Number, pattern));
        }

        return await query.OrderByDescending(d => d.Number).Take(200).ToListAsync(cancellationToken);
    }

    public Task<Document?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Documents.Include(d => d.Versions).Include(d => d.Links).AsSplitQuery().Where(d => d.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Document document) => db.Documents.Add(document);
}

internal sealed class EfEdmsUnitOfWork(EdmsDbContext db) : IEdmsUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await work(cancellationToken);
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(cancellationToken);
        if (result.IsSuccess)
        {
            await tx.CommitAsync(cancellationToken);
        }
        else
        {
            await tx.RollbackAsync(cancellationToken);
        }

        return result;
    }

    public async Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO edms.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = edms.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public async Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class
    {
        if (ids.Count == 0)
        {
            return;
        }

        // Table name comes from the EF model (never from input); ids are a parameter.
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + EdmsDbContext.SchemaName + "." + table + " WHERE id = ANY(@ids) ORDER BY id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new NpgsqlParameter("ids", ids.ToArray())], cancellationToken);
    }
}
