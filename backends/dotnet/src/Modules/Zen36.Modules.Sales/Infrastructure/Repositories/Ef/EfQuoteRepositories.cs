using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Sales.Application.Interfaces;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Infrastructure.Repositories.Ef;

internal sealed class EfQuoteRepository(SalesDbContext db) : IQuoteRepository
{
    public async Task<IReadOnlyList<SalesQuote>> ListAsync(QuoteOutcome? outcome, CancellationToken cancellationToken) =>
        await db.Quotes.AsNoTracking().Include(q => q.Lines).Where(q => outcome == null || q.Outcome == outcome)
            .OrderByDescending(q => q.Number).Take(500).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SalesQuote>> ListEndingAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        await db.Quotes.AsNoTracking()
            .Where(q => q.Status == ApprovalStatus.Approved && q.Outcome == QuoteOutcome.Open && q.ValidUntil >= from && q.ValidUntil <= to).ToListAsync(cancellationToken);

    public Task<SalesQuote?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.Quotes.Include(q => q.Lines).Where(q => q.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(SalesQuote quote) => db.Quotes.Add(quote);
}

internal sealed class EfPriceRepository(SalesDbContext db) : IPriceRepository
{
    public async Task<IReadOnlyList<PriceList>> ListAsync(bool track, CancellationToken cancellationToken)
    {
        var query = db.PriceLists.OrderBy(l => l.Code);
        return await (track ? query : query.AsNoTracking()).ToListAsync(cancellationToken);
    }

    public Task<PriceList?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.PriceLists.Include(l => l.Prices).Where(l => l.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PriceList?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.PriceLists.AsNoTracking().Include(l => l.Prices).FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public void Add(PriceList list) => db.PriceLists.Add(list);

    public async Task<IReadOnlyList<CustomerTerms>> ListTermsAsync(CancellationToken cancellationToken) => await db.CustomerTerms.AsNoTracking().ToListAsync(cancellationToken);

    public Task<CustomerTerms?> GetTermsAsync(string customerCode, bool track, CancellationToken cancellationToken)
    {
        var query = db.CustomerTerms.Where(t => t.CustomerCode == customerCode);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(CustomerTerms terms) => db.CustomerTerms.Add(terms);

    public void Remove(CustomerTerms terms) => db.CustomerTerms.Remove(terms);
}
