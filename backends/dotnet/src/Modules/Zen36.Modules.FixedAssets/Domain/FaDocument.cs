using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Domain;

/// <summary>
/// A fixed-assets record that becomes a ledger journal once approved. Posting is a separate step (other module,
/// other transaction): if the ledger refuses, the record stays Approved with <see cref="PostingError"/> set and can
/// be posted again; the ledger's idempotency key makes a repeat post return the same journal.
/// </summary>
public abstract class FaDocument : ApprovableEntity
{
    public const int PostingErrorMaxLength = 500;

    public string Number { get; protected set; } = string.Empty;

    public Guid? JournalId { get; private set; }

    public string? PostingError { get; private set; }

    public bool IsPosted => JournalId is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public Result MarkPosted(Guid journalId)
    {
        if (!ReadyToPost)
        {
            return FaErrors.NotPostable(Number);
        }

        JournalId = journalId;
        PostingError = null;
        return Result.Success();
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}
