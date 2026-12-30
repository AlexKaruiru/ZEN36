using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Infrastructure.Repositories.Ef;

internal sealed class EfAccountRepository(LedgerDbContext db) : IAccountRepository
{
    public async Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().OrderBy(a => a.Code).ToListAsync(cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Accounts.AnyAsync(a => a.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Account>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().Where(a => ids.Contains(a.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Account>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking().Where(a => codes.Contains(a.Code)).ToListAsync(cancellationToken);

    public void Add(Account account) => db.Accounts.Add(account);
}

internal sealed class EfPostingRuleRepository(LedgerDbContext db) : IPostingRuleRepository
{
    public async Task<IReadOnlyList<PostingRule>> ListAsync(CancellationToken cancellationToken) =>
        await db.PostingRules.AsNoTracking().Include(r => r.Lines).OrderBy(r => r.Code).ToListAsync(cancellationToken);

    public Task<PostingRule?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.PostingRules.Include(r => r.Lines).Where(r => r.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.PostingRules.IgnoreQueryFilters().AnyAsync(r => r.Code == code, cancellationToken);

    public void Add(PostingRule rule) => db.PostingRules.Add(rule);
}

internal sealed class EfFiscalPeriodRepository(LedgerDbContext db) : IFiscalPeriodRepository
{
    public async Task<IReadOnlyList<FiscalPeriod>> ListAsync(CancellationToken cancellationToken) =>
        await db.FiscalPeriods.AsNoTracking().OrderBy(p => p.StartDate).ToListAsync(cancellationToken);

    public async Task<FiscalPeriod?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        (await db.FiscalPeriods
            .FromSql($"SELECT * FROM ledger.fiscal_periods WHERE id = {id} FOR UPDATE")
            .ToListAsync(cancellationToken)).SingleOrDefault();

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.FiscalPeriods.AnyAsync(p => p.Code == code, cancellationToken);

    public Task<FiscalPeriod?> FindOverlappingAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken) =>
        db.FiscalPeriods.AsNoTracking()
            .Where(p => p.StartDate <= endDate && p.EndDate >= startDate)
            .OrderBy(p => p.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<FiscalPeriod?> GetForPostingAsync(DateOnly date, CancellationToken cancellationToken)
    {
        // FOR SHARE: a concurrent close (UPDATE) waits until this posting commits. Not composed further by EF.
        var rows = await db.FiscalPeriods
            .FromSql($"SELECT * FROM ledger.fiscal_periods WHERE start_date <= {date} AND end_date >= {date} FOR SHARE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public void Add(FiscalPeriod period) => db.FiscalPeriods.Add(period);
}

internal sealed class EfJournalRepository(LedgerDbContext db) : IJournalRepository
{
    public async Task<IReadOnlyList<JournalSummaryDto>> ListAsync(JournalFilter filter, CancellationToken cancellationToken)
    {
        var (from, to, accountId, search, before, take) = filter;
        var query = db.JournalEntries.AsNoTracking()
            .Where(e => (from == null || e.EntryDate >= from) && (to == null || e.EntryDate <= to) && (before == null || e.Number < before));
        if (accountId is not null)
        {
            query = query.Where(e => e.Lines.Any(l => l.AccountId == accountId));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            var number = long.TryParse(text, out var n) ? n : -1;
            var like = $"%{text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(e => e.Number == number
                || EF.Functions.ILike(e.Description, like, "\\")
                || (e.Reference != null && EF.Functions.ILike(e.Reference, like, "\\")));
        }

        return await query.OrderByDescending(e => e.Number).Take(take)
            .Select(e => new JournalSummaryDto(
                e.Id, e.Number, e.EntryDate, e.Reference, e.Description, e.Status, e.Lines.Sum(l => l.Debit), e.SourceModule, e.CreatedBy, e.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public Task<JournalEntry?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.JournalEntries.Include(e => e.Lines).FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<JournalEntry?> FindByIdempotencyKeyAsync(string key, CancellationToken cancellationToken) =>
        db.JournalEntries.AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == key, cancellationToken);

    public async Task<long> NextNumberAsync(CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends, so numbers are gap-free and never repeat.
        var numbers = await db.Database
            .SqlQuery<long>($"UPDATE ledger.journal_counters SET last_number = last_number + 1 WHERE id = 1 RETURNING last_number AS \"Value\"")
            .ToListAsync(cancellationToken);
        return numbers.Single();
    }

    public void Add(JournalEntry entry) => db.JournalEntries.Add(entry);
}

internal sealed class EfLedgerUnitOfWork(LedgerDbContext db) : ILedgerUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException
        {
            SqlState: Npgsql.PostgresErrorCodes.UniqueViolation or Npgsql.PostgresErrorCodes.ExclusionViolation,
        })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task LockAsync<TEntity>(Guid id, CancellationToken cancellationToken)
        where TEntity : Entity
    {
        var table = db.Model.FindEntityType(typeof(TEntity))!.GetTableName();
        var sql = "SELECT 1 FROM " + LedgerDbContext.SchemaName + "." + table + " WHERE id = @id FOR UPDATE";
        await db.Database.ExecuteSqlRawAsync(sql, [new Npgsql.NpgsqlParameter("id", id)], cancellationToken);
    }

    public void Forget() => db.ChangeTracker.Clear();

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
}

internal sealed class EfTaxCodeRepository(LedgerDbContext db) : ITaxCodeRepository
{
    public async Task<IReadOnlyList<TaxCode>> ListAsync(CancellationToken cancellationToken) =>
        await db.TaxCodes.AsNoTracking().OrderBy(t => t.Code).ToListAsync(cancellationToken);

    public Task<TaxCode?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.TaxCodes.Where(t => t.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.TaxCodes.IgnoreQueryFilters().AnyAsync(t => t.Code == code, cancellationToken);

    public void Add(TaxCode taxCode) => db.TaxCodes.Add(taxCode);
}

internal sealed class EfCurrencyRepository(LedgerDbContext db) : ICurrencyRepository
{
    public async Task<IReadOnlyList<Currency>> ListAsync(CancellationToken cancellationToken) =>
        await db.Currencies.AsNoTracking().OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(cancellationToken);

    public Task<Currency?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Currencies.Where(c => c.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Currency?> GetBaseAsync(CancellationToken cancellationToken) =>
        db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBase, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Currencies.AnyAsync(c => c.Code == code, cancellationToken);

    public void Add(Currency currency) => db.Currencies.Add(currency);
}

internal sealed class EfExchangeRateRepository(LedgerDbContext db) : IExchangeRateRepository
{
    public async Task<IReadOnlyList<ExchangeRate>> ListAsync(string? currencyCode, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var query = db.ExchangeRates.AsNoTracking();
        if (currencyCode is not null)
        {
            query = query.Where(r => r.CurrencyCode == currencyCode);
        }

        if (from is { } f)
        {
            query = query.Where(r => r.RateDate >= f);
        }

        if (to is { } t)
        {
            query = query.Where(r => r.RateDate <= t);
        }

        return await query.OrderBy(r => r.CurrencyCode).ThenByDescending(r => r.RateDate).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<ExchangeRate?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.ExchangeRates.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(string currencyCode, DateOnly rateDate, CancellationToken cancellationToken) =>
        db.ExchangeRates.IgnoreQueryFilters().AnyAsync(r => r.CurrencyCode == currencyCode && r.RateDate == rateDate, cancellationToken);

    public Task<ExchangeRate?> GetEffectiveAsync(string currencyCode, DateOnly date, CancellationToken cancellationToken) =>
        db.ExchangeRates.AsNoTracking()
            .Where(r => r.CurrencyCode == currencyCode && r.RateDate <= date && r.Status == SharedKernel.Auditing.ApprovalStatus.Approved)
            .OrderByDescending(r => r.RateDate)
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(ExchangeRate rate) => db.ExchangeRates.Add(rate);
}

internal sealed class EfCustomerRepository(LedgerDbContext db) : ICustomerRepository
{
    public async Task<IReadOnlyList<Customer>> ListAsync(CancellationToken cancellationToken) =>
        await db.Customers.AsNoTracking().OrderBy(c => c.Code).ToListAsync(cancellationToken);

    public Task<Customer?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Customers.Where(c => c.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Customers.AnyAsync(c => c.Code == code, cancellationToken);

    public void Add(Customer customer) => db.Customers.Add(customer);
}

internal sealed class EfArInvoiceRepository(LedgerDbContext db) : IArInvoiceRepository
{
    public async Task<IReadOnlyList<ArInvoice>> ListAsync(string? customerCode, bool openOnly, CancellationToken cancellationToken)
    {
        var query = db.ArInvoices.AsNoTracking().Include(i => i.Lines).AsQueryable();
        if (customerCode is not null)
        {
            query = query.Where(i => i.CustomerCode == customerCode);
        }

        if (openOnly)
        {
            query = query.Where(i => i.JournalId != null && i.AmountPaid < i.GrossTotal);
        }

        return await query.OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.Number).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<ArInvoice?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.ArInvoices.Include(i => i.Lines).Where(i => i.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ArInvoice>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.ArInvoices.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ArInvoice>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var array = ids.ToArray();
        return await db.ArInvoices
            .FromSql($"SELECT * FROM ledger.ar_invoices WHERE id = ANY({array}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
    }

    public Task<ArInvoice?> FindByReferenceAsync(Guid customerId, string reference, CancellationToken cancellationToken) =>
        db.ArInvoices.IgnoreQueryFilters().AsNoTracking().Where(i => i.CustomerId == customerId && i.Reference == reference)
            .OrderBy(i => i.Number).FirstOrDefaultAsync(cancellationToken);

    public async Task<decimal> ExposureAsync(Guid customerId, Guid? exceptInvoiceId, CancellationToken cancellationToken) =>
        await db.ArInvoices
            .Where(i => i.CustomerId == customerId && i.Id != exceptInvoiceId
                && (i.Status == SharedKernel.Auditing.ApprovalStatus.Pending || i.Status == SharedKernel.Auditing.ApprovalStatus.Approved))
            .SumAsync(i => i.GrossTotal - i.AmountPaid, cancellationToken);

    public void Add(ArInvoice invoice) => db.ArInvoices.Add(invoice);
}

internal sealed class EfArReceiptRepository(LedgerDbContext db) : IArReceiptRepository
{
    public async Task<IReadOnlyList<ArReceipt>> ListAsync(string? customerCode, CancellationToken cancellationToken)
    {
        var query = db.ArReceipts.AsNoTracking().Include(r => r.Allocations).AsQueryable();
        if (customerCode is not null)
        {
            query = query.Where(r => r.CustomerCode == customerCode);
        }

        return await query.OrderByDescending(r => r.ReceiptDate).ThenByDescending(r => r.Number).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<ArReceipt?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.ArReceipts.Include(r => r.Allocations).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(ArReceipt receipt) => db.ArReceipts.Add(receipt);
}

internal sealed class EfDocumentNumbers(LedgerDbContext db) : IDocumentNumbers
{
    public async Task<long> NextAsync(string series, CancellationToken cancellationToken)
    {
        // Row lock held until the surrounding transaction ends: gap-free, never repeated.
        var numbers = await db.Database.SqlQuery<long>($"""
            INSERT INTO ledger.document_counters (series, last_number) VALUES ({series}, 1)
            ON CONFLICT (series) DO UPDATE SET last_number = ledger.document_counters.last_number + 1
            RETURNING last_number AS "Value"
            """).ToListAsync(cancellationToken);
        return numbers.Single();
    }
}

internal sealed class EfSupplierRepository(LedgerDbContext db) : ISupplierRepository
{
    public async Task<IReadOnlyList<Supplier>> ListAsync(CancellationToken cancellationToken) =>
        await db.Suppliers.AsNoTracking().OrderBy(c => c.Code).ToListAsync(cancellationToken);

    public Task<Supplier?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Suppliers.Where(c => c.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Suppliers.AnyAsync(c => c.Code == code, cancellationToken);

    public void Add(Supplier supplier) => db.Suppliers.Add(supplier);
}

internal sealed class EfApBillRepository(LedgerDbContext db) : IApBillRepository
{
    public async Task<IReadOnlyList<ApBill>> ListAsync(string? supplierCode, bool openOnly, CancellationToken cancellationToken)
    {
        var query = db.ApBills.AsNoTracking().Include(i => i.Lines).AsQueryable();
        if (supplierCode is not null)
        {
            query = query.Where(i => i.SupplierCode == supplierCode);
        }

        if (openOnly)
        {
            query = query.Where(i => i.JournalId != null && i.AmountPaid < i.GrossTotal);
        }

        return await query.OrderByDescending(i => i.BillDate).ThenByDescending(i => i.Number).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<ApBill?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.ApBills.Include(i => i.Lines).Where(i => i.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApBill>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.ApBills.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ApBill>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var array = ids.ToArray();
        return await db.ApBills
            .FromSql($"SELECT * FROM ledger.ap_bills WHERE id = ANY({array}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
    }

    public Task<bool> SupplierInvoiceExistsAsync(Guid supplierId, string supplierInvoiceNumber, Guid? exceptBillId, CancellationToken cancellationToken) =>
        db.ApBills.IgnoreQueryFilters().AnyAsync(b => b.SupplierId == supplierId && b.SupplierInvoiceNumber == supplierInvoiceNumber && b.Id != exceptBillId, cancellationToken);

    public Task<ApBill?> FindBySupplierInvoiceAsync(Guid supplierId, string supplierInvoiceNumber, CancellationToken cancellationToken) =>
        db.ApBills.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.SupplierId == supplierId && b.SupplierInvoiceNumber == supplierInvoiceNumber, cancellationToken);

    public void Add(ApBill bill) => db.ApBills.Add(bill);
}

internal sealed class EfApPaymentRepository(LedgerDbContext db) : IApPaymentRepository
{
    public async Task<IReadOnlyList<ApPayment>> ListAsync(string? supplierCode, CancellationToken cancellationToken)
    {
        var query = db.ApPayments.AsNoTracking().Include(r => r.Allocations).AsQueryable();
        if (supplierCode is not null)
        {
            query = query.Where(r => r.SupplierCode == supplierCode);
        }

        return await query.OrderByDescending(r => r.PaymentDate).ThenByDescending(r => r.Number).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<ApPayment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.ApPayments.Include(r => r.Allocations).Where(r => r.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(ApPayment payment) => db.ApPayments.Add(payment);
}

internal sealed class EfBankAccountRepository(LedgerDbContext db) : IBankAccountRepository
{
    public async Task<IReadOnlyList<BankAccount>> ListAsync(CancellationToken cancellationToken) =>
        await db.BankAccounts.AsNoTracking().OrderBy(b => b.Code).ToListAsync(cancellationToken);

    public Task<BankAccount?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.BankAccounts.Where(b => b.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<BankAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.BankAccounts.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.BankAccounts.AnyAsync(b => b.Code == code, cancellationToken);

    public Task<bool> GlInUseAsync(string glAccountCode, CancellationToken cancellationToken) =>
        db.BankAccounts.AnyAsync(b => b.GlAccountCode == glAccountCode, cancellationToken);

    public void Add(BankAccount bank) => db.BankAccounts.Add(bank);
}

internal sealed class EfBankEntryRepository(LedgerDbContext db) : IBankEntryRepository
{
    public async Task<IReadOnlyList<BankEntry>> ListAsync(string? bankAccountCode, CancellationToken cancellationToken)
    {
        var query = db.BankEntries.AsNoTracking();
        if (bankAccountCode is not null)
        {
            query = query.Where(e => e.BankAccountCode == bankAccountCode || e.ToBankAccountCode == bankAccountCode);
        }

        return await query.OrderByDescending(e => e.EntryDate).ThenByDescending(e => e.Number).Take(1000).ToListAsync(cancellationToken);
    }

    public Task<BankEntry?> GetAsync(Guid id, bool track, CancellationToken cancellationToken)
    {
        var query = db.BankEntries.Where(e => e.Id == id);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(BankEntry entry) => db.BankEntries.Add(entry);
}

internal sealed class EfBankStatementRepository(LedgerDbContext db) : IBankStatementRepository
{
    public async Task<IReadOnlyList<BankStatementLine>> ListAsync(Guid bankAccountId, DateOnly? asOf, bool unmatchedOnly, bool track, CancellationToken cancellationToken)
    {
        var query = db.BankStatementLines.Where(l => l.BankAccountId == bankAccountId);
        if (asOf is { } day)
        {
            query = query.Where(l => l.LineDate <= day);
        }

        if (unmatchedOnly)
        {
            query = asOf is { } cutOff
                ? query.Where(l => l.MatchedJournalLineId == null
                    || db.JournalEntries.Any(e => e.EntryDate > cutOff && e.Lines.Any(j => j.Id == l.MatchedJournalLineId)))
                : query.Where(l => l.MatchedJournalLineId == null);
        }

        return await (track ? query : query.AsNoTracking()).OrderBy(l => l.LineDate).ThenBy(l => l.Id).ToListAsync(cancellationToken);
    }

    public Task<BankStatementLine?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.BankStatementLines.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public async Task<decimal> BalanceAsync(Guid bankAccountId, DateOnly asOf, CancellationToken cancellationToken) =>
        await db.BankStatementLines.Where(l => l.BankAccountId == bankAccountId && l.LineDate <= asOf).SumAsync(l => l.Amount, cancellationToken);

    public Task<bool> JournalLineMatchedAsync(Guid journalLineId, CancellationToken cancellationToken) =>
        db.BankStatementLines.AnyAsync(l => l.MatchedJournalLineId == journalLineId, cancellationToken);

    public void AddRange(IEnumerable<BankStatementLine> lines) => db.BankStatementLines.AddRange(lines);

    public void Remove(BankStatementLine line) => db.BankStatementLines.Remove(line);
}

internal sealed class EfBookLineQueries(LedgerDbContext db) : IBookLineQueries
{
    public async Task<IReadOnlyList<BookLine>> UnmatchedAsync(string glAccountCode, DateOnly? asOf, CancellationToken cancellationToken)
    {
        var accountId = await AccountIdAsync(glAccountCode, cancellationToken);
        var query =
            from e in db.JournalEntries.AsNoTracking()
            from l in e.Lines
            where l.AccountId == accountId
            select new
            {
                l.Id, e.Number, e.EntryDate, e.Description, Amount = l.Debit - l.Credit,
                Matched = db.BankStatementLines.Any(s => s.MatchedJournalLineId == l.Id),
            };
        query = asOf is { } day
            ? query.Where(x => x.EntryDate <= day && !db.BankStatementLines.Any(s => s.MatchedJournalLineId == x.Id && s.LineDate <= day))
            : query.Where(x => !x.Matched);

        var rows = await query.OrderBy(x => x.EntryDate).ThenBy(x => x.Number).ToListAsync(cancellationToken);
        return rows.Select(x => new BookLine(x.Id, x.Number, x.EntryDate, x.Description, x.Amount, x.Matched)).ToList();
    }

    public async Task<(BookLine Line, string AccountCode)?> GetAsync(Guid journalLineId, CancellationToken cancellationToken)
    {
        var row = await (
            from e in db.JournalEntries.AsNoTracking()
            from l in e.Lines
            where l.Id == journalLineId
            select new { l.Id, e.Number, e.EntryDate, e.Description, Amount = l.Debit - l.Credit, l.AccountCode })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : (new BookLine(row.Id, row.Number, row.EntryDate, row.Description, row.Amount), row.AccountCode);
    }

    public async Task<decimal> BalanceAsync(string glAccountCode, DateOnly asOf, CancellationToken cancellationToken)
    {
        var accountId = await AccountIdAsync(glAccountCode, cancellationToken);
        return await (
            from e in db.JournalEntries
            from l in e.Lines
            where l.AccountId == accountId && e.EntryDate <= asOf
            select l.Debit - l.Credit).SumAsync(cancellationToken);
    }

    /// <summary>Filter by account id: journal_lines is indexed on account_id, not on the code.</summary>
    private Task<Guid> AccountIdAsync(string code, CancellationToken cancellationToken) =>
        db.Accounts.Where(a => a.Code == code).Select(a => a.Id).FirstOrDefaultAsync(cancellationToken);
}

internal sealed class EfBudgetRepository(LedgerDbContext db) : IBudgetRepository
{
    public async Task<IReadOnlyList<Budget>> ListAsync(CancellationToken cancellationToken) =>
        await db.Budgets.AsNoTracking().Include(b => b.Lines).OrderByDescending(b => b.StartMonth).ThenBy(b => b.Code).ToListAsync(cancellationToken);

    public Task<Budget?> GetAsync(string code, bool track, CancellationToken cancellationToken)
    {
        var query = db.Budgets.Include(b => b.Lines).Where(b => b.Code == code);
        return (track ? query : query.AsNoTracking()).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) =>
        db.Budgets.IgnoreQueryFilters().AnyAsync(b => b.Code == code, cancellationToken);

    public void Add(Budget budget) => db.Budgets.Add(budget);
}

internal sealed class EfActualsQuery(LedgerDbContext db) : IActualsQuery
{
    public async Task<IReadOnlyDictionary<Guid, (decimal Debit, decimal Credit)>> TotalsAsync(
        IReadOnlyCollection<Guid> accountIds, DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        var ids = accountIds.ToArray();
        var rows = await (
            from e in db.JournalEntries.AsNoTracking()
            from l in e.Lines
            where ids.Contains(l.AccountId) && e.EntryDate >= start && e.EntryDate <= end
                && e.SourceModule != FinancialStatements.YearEndSource // closing the year would set every actual to 0
            group l by l.AccountId into g
            select new { AccountId = g.Key, Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit) })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(r => r.AccountId, r => (r.Debit, r.Credit));
    }
}

internal sealed class EfAccountBalanceQuery(LedgerDbContext db) : IAccountBalanceQuery
{
    public async Task<IReadOnlyList<AccountBalance>> BalancesAsync(DateOnly? start, DateOnly end, CancellationToken cancellationToken, bool excludeYearEnd = false)
    {
        var lines =
            from e in db.JournalEntries.AsNoTracking()
            from l in e.Lines
            where e.EntryDate <= end && (!excludeYearEnd || e.SourceModule != FinancialStatements.YearEndSource)
            select new { e.EntryDate, l.AccountId, l.Debit, l.Credit };
        if (start is { } first)
        {
            lines = lines.Where(x => x.EntryDate >= first);
        }

        var sums = await lines
            .GroupBy(x => x.AccountId)
            .Select(g => new { AccountId = g.Key, Debit = g.Sum(x => x.Debit), Credit = g.Sum(x => x.Credit) })
            .ToListAsync(cancellationToken);
        var accounts = await db.Accounts.AsNoTracking().IgnoreQueryFilters().ToDictionaryAsync(a => a.Id, cancellationToken);
        return sums
            .Where(s => accounts.ContainsKey(s.AccountId))
            .Select(s => new AccountBalance(accounts[s.AccountId].Code, accounts[s.AccountId].Name, accounts[s.AccountId].Type, s.Debit, s.Credit))
            .ToList();
    }
}

internal sealed class EfTaxRegister(LedgerDbContext db, IEnumerable<Contracts.ITaxDocumentSource> others) : Contracts.ITaxRegister
{
    public async Task<IReadOnlyList<Contracts.TaxDocument>> ListAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rates = await db.TaxCodes.AsNoTracking().ToDictionaryAsync(t => t.Code, t => t.Rate, cancellationToken);
        var customers = await db.Customers.AsNoTracking().ToDictionaryAsync(c => c.Id, c => (c.Name, c.TaxNumber), cancellationToken);
        var suppliers = await db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Id, s => (s.Name, s.TaxNumber), cancellationToken);
        var invoices = await db.ArInvoices.AsNoTracking().Include(i => i.Lines)
            .Where(i => i.JournalId != null && i.InvoiceDate >= from && i.InvoiceDate <= to).ToListAsync(cancellationToken);
        var bills = await db.ApBills.AsNoTracking().Include(b => b.Lines)
            .Where(b => b.JournalId != null && b.BillDate >= from && b.BillDate <= to).ToListAsync(cancellationToken);

        var notes = await db.TradeNotes.AsNoTracking().Include(n => n.Lines)
            .Where(n => n.JournalId != null && n.Date >= from && n.Date <= to).ToListAsync(cancellationToken);

        static decimal Base(decimal amount, decimal? rate) => rate is { } r ? decimal.Round(amount * r, 2, MidpointRounding.AwayFromZero) : amount;
        decimal Rate(string? code) => code is not null && rates.TryGetValue(code, out var r) ? r : 0;

        var sales = invoices.Select(i => new Contracts.TaxDocument(Contracts.TaxDocumentKind.Sale, i.Number, null, i.InvoiceDate, i.CustomerCode,
            customers[i.CustomerId].Name, customers[i.CustomerId].TaxNumber, i.CurrencyCode, i.Description,
            [.. i.Lines.OrderBy(l => l.LineNo).Select(l => new Contracts.TaxDocumentLine(l.Description, l.TaxCode, Rate(l.TaxCode), Base(l.Net, i.ExchangeRate), Base(l.Tax, i.ExchangeRate)))]));
        var purchases = bills.Select(b => new Contracts.TaxDocument(Contracts.TaxDocumentKind.Purchase, b.Number, b.SupplierInvoiceNumber, b.BillDate, b.SupplierCode,
            suppliers[b.SupplierId].Name, suppliers[b.SupplierId].TaxNumber, b.CurrencyCode, b.Description,
            [.. b.Lines.OrderBy(l => l.LineNo).Select(l => new Contracts.TaxDocumentLine(l.Description, l.TaxCode, Rate(l.TaxCode), Base(l.Net, b.ExchangeRate), Base(l.Tax, b.ExchangeRate)))]));
        var credits = notes.Select(n =>
        {
            var (name, pin) = n.Side == TradeSide.Receivable ? customers[n.PartyId] : suppliers[n.PartyId];
            return new Contracts.TaxDocument(n.Side == TradeSide.Receivable ? Contracts.TaxDocumentKind.Sale : Contracts.TaxDocumentKind.Purchase,
                n.Number, n.PartyNumber, n.Date, n.PartyCode, name, pin, n.CurrencyCode, n.Description,
                [.. n.Lines.OrderBy(l => l.LineNo).Select(l => new Contracts.TaxDocumentLine(l.Description, l.TaxCode, Rate(l.TaxCode), -Base(l.Net, n.ExchangeRate), -Base(l.Tax, n.ExchangeRate)))],
                IsNote: true);
        });
        var added = new List<Contracts.TaxDocument>();
        foreach (var source in others)
        {
            added.AddRange((await source.ListAsync(from, to, cancellationToken))
                .Select(d => d with { Lines = [.. d.Lines.Select(l => l with { TaxRate = Rate(l.TaxCode) })] }));
        }

        return [.. sales.Concat(purchases).Concat(credits).Concat(added).OrderBy(d => d.Date).ThenBy(d => d.Kind).ThenBy(d => d.Number)];
    }
}
