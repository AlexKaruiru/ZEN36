using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Clients.Application;
using Zen36.Modules.Clients.Domain;

namespace Zen36.Modules.Clients.Infrastructure;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> b)
    {
        b.ToTable("clients");
        b.Property(x => x.Code).HasMaxLength(20).IsRequired();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Stage).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Version).IsConcurrencyToken();
        b.Property(x => x.SetupJson).HasColumnType("jsonb").IsRequired();
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class ClientVersionConfiguration : IEntityTypeConfiguration<ClientVersion>
{
    public void Configure(EntityTypeBuilder<ClientVersion> b)
    {
        b.ToTable("client_versions");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Stage).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.SetupJson).HasColumnType("jsonb").IsRequired();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.SavedBy).HasMaxLength(100).IsRequired();
        b.HasOne<Client>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ClientId, x.Number }).IsUnique();
    }
}

internal sealed class EfClientStore(ClientsDbContext db) : IClientStore
{
    public async Task<IReadOnlyList<Client>> ListAsync(CancellationToken cancellationToken) =>
        await db.Set<Client>().AsNoTracking().OrderBy(c => c.Name).Take(1000).ToListAsync(cancellationToken);

    public Task<Client?> GetAsync(Guid id, CancellationToken cancellationToken) => db.Set<Client>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ClientVersion>> VersionsAsync(Guid clientId, CancellationToken cancellationToken) =>
        await db.Set<ClientVersion>().AsNoTracking().Where(v => v.ClientId == clientId).OrderByDescending(v => v.Number).ToListAsync(cancellationToken);

    public void Add(Client client) => db.Add(client);

    public void Add(ClientVersion version) => db.Add(version);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
