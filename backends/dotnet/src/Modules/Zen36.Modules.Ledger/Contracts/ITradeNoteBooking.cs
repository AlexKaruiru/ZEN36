using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>
/// How other modules take back what they billed (Sales: goods returned) or were billed (Procurement: goods sent back). The note follows the
/// approval policy ("fin.ar_credit_note", "fin.ap_debit_note") and posts
/// once approved. Idempotent on source module and reference: calling again gives the same note.
/// </summary>
public interface ITradeNoteBooking
{
    /// <summary>For a posted customer invoice, and at most what was not credited on it before.</summary>
    Task<Result<TradeNoteBooked>> CreditInvoiceAsync(CreditInvoiceCommand command, CancellationToken cancellationToken);

    /// <summary>For a posted supplier bill, and at most what was not debited on it before.</summary>
    Task<Result<TradeNoteBooked>> DebitBillAsync(DebitBillCommand command, CancellationToken cancellationToken);
}

/// <param name="Reference">The caller's own number, max 50, unique in that module.</param>
public sealed record CreditInvoiceCommand(
    string CustomerCode, Guid InvoiceId, DateOnly Date, string Reference, string Description, IReadOnlyList<ArInvoiceLineInput> Lines, string SourceModule);

/// <param name="Reference">The caller's own number, max 50, unique in that module.</param>
public sealed record DebitBillCommand(
    string SupplierCode, Guid BillId, DateOnly Date, string Reference, string Description, IReadOnlyList<ApBillLineInput> Lines, string SourceModule);

public sealed record TradeNoteBooked(Guid NoteId, string Number, decimal GrossTotal, bool Posted);
