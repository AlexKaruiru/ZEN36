using Zen36.SharedKernel;

namespace Zen36.Modules.Edms.Contracts;

/// <summary>
/// How other modules attach documents to their records and list them: they never store files themselves.
/// Record keys are (module licence code, record type, record id), e.g. ("proc", "proc.purchase_order", "&lt;guid&gt;").
/// </summary>
public interface IDocumentAttachments
{
    /// <summary>Documents linked to the record (archived ones left out), newest first.</summary>
    Task<IReadOnlyList<AttachmentInfo>> ListAsync(string module, string recordType, string recordId, CancellationToken cancellationToken);

    /// <summary>Links an existing document to the record; linking twice is a no-op.</summary>
    Task<Result> LinkAsync(Guid documentId, string module, string recordType, string recordId, CancellationToken cancellationToken);
}

public sealed record AttachmentInfo(Guid DocumentId, string Number, string Title, string FileName, int Version, long SizeBytes, string ContentType);
