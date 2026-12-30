using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Pos.Infrastructure;

/// <summary>Every receipt of a posted shift for the VAT return and eTIMS, on the day it was sold (a shift can end after midnight).</summary>
internal sealed class TillTaxDocuments(PosDbContext db, IBaseCurrency baseCurrency) : ITaxDocumentSource
{
    public async Task<IReadOnlyList<TaxDocument>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var (start, end) = (BusinessTime.StartOf(from), BusinessTime.StartOf(to.AddDays(1)));
        var sales = await db.Sales.AsNoTracking().Include(s => s.Lines)
            .Where(s => s.Status == SaleStatus.Completed && s.SoldAt >= start && s.SoldAt < end
                && db.Shifts.Any(sh => sh.Id == s.ShiftId && sh.JournalNumber != null))
            .ToListAsync(cancellationToken);
        if (sales.Count == 0)
        {
            return [];
        }

        var currency = await baseCurrency.GetCodeAsync(cancellationToken) ?? string.Empty;
        return [.. sales.Select(s => new TaxDocument(TaxDocumentKind.Sale, s.Number, null, BusinessTime.DayOf(s.SoldAt), string.Empty,
            s.CustomerName ?? "Till customer", null, currency, "Till receipt",
            [.. s.Lines.OrderBy(l => l.LineNo).Select(l => new TaxDocumentLine(l.Description, l.TaxCode, 0, l.Net, l.Tax))]))];
    }
}
