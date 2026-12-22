using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zen36.Modules.Edms.Domain;

namespace Zen36.Modules.Edms.Infrastructure.Configurations;

// Freeze and no-delete triggers are hand-written SQL (db/postgres/migrations/edms/002_edms_guards.sql).
internal sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> b)
    {
        b.ToTable("folders");
        b.HasKey(x => x.Id);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Path).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => x.Path).IsUnique();
        b.HasOne<Folder>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("documents", t => t.HasCheckConstraint("ck_documents_version", "current_version >= 1"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Category).HasMaxLength(50);
        b.Property(x => x.Tags).IsRequired();
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => x.FolderId);
        b.HasIndex(x => x.Tags).HasMethod("gin");
        b.HasOne<Folder>().WithMany().HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Versions).WithOne().HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Links).WithOne().HasForeignKey(l => l.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Versions).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Links).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DocumentVersionConfiguration : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> b)
    {
        b.ToTable("document_versions", t => t.HasCheckConstraint("ck_document_versions_file", "size_bytes > 0 AND length(sha256) = 64"));
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength().IsRequired();
        b.Property(x => x.Comment).HasMaxLength(500);
        b.HasIndex(x => new { x.DocumentId, x.VersionNo }).IsUnique();
        b.HasIndex(x => x.Sha256);
    }
}

internal sealed class DocumentLinkConfiguration : IEntityTypeConfiguration<DocumentLink>
{
    public void Configure(EntityTypeBuilder<DocumentLink> b)
    {
        b.ToTable("document_links");
        b.Property(x => x.Id).ValueGeneratedNever(); // ids made in code: new rows on a tracked parent are inserts
        b.HasKey(x => x.Id);
        b.Property(x => x.Module).HasMaxLength(20).IsRequired();
        b.Property(x => x.RecordType).HasMaxLength(50).IsRequired();
        b.Property(x => x.RecordId).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.DocumentId, x.Module, x.RecordType, x.RecordId }).IsUnique();
        b.HasIndex(x => new { x.Module, x.RecordType, x.RecordId });
    }
}

internal sealed class EdmsDocumentCounterConfiguration : IEntityTypeConfiguration<EdmsDocumentCounter>
{
    public void Configure(EntityTypeBuilder<EdmsDocumentCounter> b)
    {
        b.ToTable("document_counters");
        b.HasKey(x => x.Series);
        b.Property(x => x.Series).HasMaxLength(30);
    }
}
