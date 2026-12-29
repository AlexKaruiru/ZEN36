using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Infrastructure.Repositories.Ef;

internal sealed class EfTradeCreditRepository(LedgerDbContext db) : ITradeCreditRepository
{
    private const int Most = 1000;

    public async Task<TradeParty?> GetPartyAsync(TradeSide side, string code, CancellationToken cancellationToken) =>
        side == TradeSide.Receivable
            ? await db.Customers.Where(c => c.Code == code).Select(c => new TradeParty(c.Id, c.Code, c.CurrencyCode, c.ReceivableAccountCode)).FirstOrDefaultAsync(cancellationToken)
            : await db.Suppliers.Where(s => s.Code == code).Select(s => new TradeParty(s.Id, s.Code, s.CurrencyCode, s.PayableAccountCode)).FirstOrDefaultAsync(cancellationToken);

    public async Task<IOpenDocument?> GetDocumentAsync(TradeSide side, Guid id, CancellationToken cancellationToken) =>
        side == TradeSide.Receivable
            ? await db.ArInvoices.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            : await db.ApBills.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<IReadOnlyList<IOpenDocument>> LockDocumentsAsync(TradeSide side, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var array = ids.ToArray();
        return side == TradeSide.Receivable
            ? await db.ArInvoices.FromSql($"SELECT * FROM ledger.ar_invoices WHERE id = ANY({array}) ORDER BY id FOR UPDATE").ToListAsync(cancellationToken)
            : await db.ApBills.FromSql($"SELECT * FROM ledger.ap_bills WHERE id = ANY({array}) ORDER BY id FOR UPDATE").ToListAsync(cancellationToken);
    }

    public Task<ICreditSource?> GetSourceAsync(TradeSide side, CreditKind kind, Guid id, CancellationToken cancellationToken) =>
        SourceAsync(side, kind, id, false, cancellationToken);

    public async Task<ICreditSource?> LockSourceAsync(TradeSide side, CreditKind kind, Guid id, CancellationToken cancellationToken)
    {
        await (kind == CreditKind.Note ? db.Database.ExecuteSqlAsync($"SELECT 1 FROM ledger.trade_notes WHERE id = {id} FOR UPDATE", cancellationToken)
            : side == TradeSide.Receivable ? db.Database.ExecuteSqlAsync($"SELECT 1 FROM ledger.ar_receipts WHERE id = {id} FOR UPDATE", cancellationToken)
            : db.Database.ExecuteSqlAsync($"SELECT 1 FROM ledger.ap_payments WHERE id = {id} FOR UPDATE", cancellationToken));
        return await SourceAsync(side, kind, id, true, cancellationToken);
    }

    private async Task<ICreditSource?> SourceAsync(TradeSide side, CreditKind kind, Guid id, bool track, CancellationToken cancellationToken)
    {
        if (kind == CreditKind.Note)
        {
            return await GetNoteAsync(side, id, track, cancellationToken);
        }

        if (side == TradeSide.Receivable)
        {
            var receipts = db.ArReceipts.Include(r => r.Allocations).Where(r => r.Id == id);
            return await (track ? receipts : receipts.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
        }

        var payments = db.ApPayments.Include(p => p.Allocations).Where(p => p.Id == id);
        return await (track ? payments : payments.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ICreditSource>> ListOpenAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken)
    {
        IEnumerable<ICreditSource> settlements = side == TradeSide.Receivable
            ? await db.ArReceipts.AsNoTracking().Include(r => r.Allocations)
                .Where(r => (partyCode == null || r.CustomerCode == partyCode) && r.JournalId != null && r.Allocations.Sum(a => a.Amount) + r.CreditUsed < r.Amount)
                .OrderBy(r => r.ReceiptDate).Take(Most).ToListAsync(cancellationToken)
            : await db.ApPayments.AsNoTracking().Include(p => p.Allocations)
                .Where(p => (partyCode == null || p.SupplierCode == partyCode) && p.JournalId != null && p.Allocations.Sum(a => a.Amount) + p.CreditUsed < p.Amount)
                .OrderBy(p => p.PaymentDate).Take(Most).ToListAsync(cancellationToken);
        var notes = await Notes(side).AsNoTracking()
            .Where(n => (partyCode == null || n.PartyCode == partyCode) && n.JournalId != null && n.CreditUsed < n.GrossTotal)
            .OrderBy(n => n.Date).Take(Most).ToListAsync(cancellationToken);
        return [.. settlements.Concat(notes).OrderBy(s => s.Date).ThenBy(s => s.Number)];
    }

    public async Task<IReadOnlyList<TradeNote>> ListNotesAsync(TradeSide side, string? partyCode, Guid? documentId, CancellationToken cancellationToken) =>
        await Notes(side).AsNoTracking().Include(n => n.Lines)
            .Where(n => (partyCode == null || n.PartyCode == partyCode) && (documentId == null || n.ArInvoiceId == documentId || n.ApBillId == documentId))
            .OrderByDescending(n => n.Date).ThenByDescending(n => n.Number).Take(Most).ToListAsync(cancellationToken);

    public Task<TradeNote?> GetNoteAsync(TradeSide side, Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = Notes(side).Include(n => n.Lines).Where(n => n.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<TradeNote?> FindNoteAsync(string sourceModule, string reference, CancellationToken cancellationToken) =>
        db.Set<TradeNote>().AsNoTracking().FirstOrDefaultAsync(n => n.SourceModule == sourceModule && n.Reference == reference, cancellationToken);

    public async Task<IReadOnlyList<TradeRefund>> ListRefundsAsync(TradeSide side, string? partyCode, CancellationToken cancellationToken) =>
        await Refunds(side).AsNoTracking().Where(r => partyCode == null || r.PartyCode == partyCode)
            .OrderByDescending(r => r.Date).ThenByDescending(r => r.Number).Take(Most).ToListAsync(cancellationToken);

    public Task<TradeRefund?> GetRefundAsync(TradeSide side, Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = Refunds(side).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CreditUse>> ListUsesAsync(TradeSide side, string? partyCode, Guid? recordId, CancellationToken cancellationToken) =>
        await db.CreditUses.AsNoTracking()
            .Where(u => u.Side == side && (partyCode == null || u.PartyCode == partyCode)
                && (recordId == null || u.ArReceiptId == recordId || u.ApPaymentId == recordId || u.TradeNoteId == recordId
                    || u.ArInvoiceId == recordId || u.ApBillId == recordId || u.TradeRefundId == recordId))
            .OrderByDescending(u => u.Date).ThenByDescending(u => u.CreatedAt).Take(Most).ToListAsync(cancellationToken);

    public void Add(AuditableEntity record) => db.Add(record);

    private IQueryable<TradeNote> Notes(TradeSide side) => side == TradeSide.Receivable ? db.TradeNotes.OfType<ArCreditNote>() : db.TradeNotes.OfType<ApDebitNote>();

    private IQueryable<TradeRefund> Refunds(TradeSide side) => side == TradeSide.Receivable ? db.TradeRefunds.OfType<ArRefund>() : db.TradeRefunds.OfType<ApRefund>();
}
