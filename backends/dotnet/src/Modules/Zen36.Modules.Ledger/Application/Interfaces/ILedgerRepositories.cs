using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Domain;

namespace Zen36.Modules.Ledger.Application.Interfaces;

// Ports. Adapters live in Infrastructure/Repositories (EF Core now; a stored-procedure adapter can be added
// for customers who want procs, and must pass the same tests).
public interface IAccountRepository
{
    Task<IReadOnlyList<Account>> ListAsync(CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<Account>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Account>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    void Add(Account account);
}

public interface IPostingRuleRepository
{
    Task<IReadOnlyList<PostingRule>> ListAsync(CancellationToken cancellationToken);

    /// <summary>With lines. <paramref name="track"/> true for changes.</summary>
    Task<PostingRule?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    /// <summary>Includes soft-deleted rules: codes are never reused.</summary>
    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(PostingRule rule);
}

public interface IFiscalPeriodRepository
{
    Task<IReadOnlyList<FiscalPeriod>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Tracked and row-locked (FOR UPDATE), for close/reopen: two racing calls run one after the
    /// other, so the second sees the first's result. Call inside InTransactionAsync.</summary>
    Task<FiscalPeriod?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    /// <summary>The first period whose dates overlap [start, end], if any.</summary>
    Task<FiscalPeriod?> FindOverlappingAsync(DateOnly startDate, DateOnly endDate, CancellationToken cancellationToken);

    /// <summary>
    /// The period covering <paramref name="date"/>, share-locked until the transaction ends, so the period
    /// can't be closed while a journal is being posted into it. Call inside InTransactionAsync.
    /// </summary>
    Task<FiscalPeriod?> GetForPostingAsync(DateOnly date, CancellationToken cancellationToken);

    void Add(FiscalPeriod period);
}

public interface IJournalRepository
{
    /// <summary>Newest number first.</summary>
    Task<IReadOnlyList<JournalSummaryDto>> ListAsync(JournalFilter filter, CancellationToken cancellationToken);

    Task<JournalEntry?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<JournalEntry?> FindByIdempotencyKeyAsync(string key, CancellationToken cancellationToken);

    /// <summary>Next gap-free journal number. Must be called inside <see cref="ILedgerUnitOfWork.InTransactionAsync{T}"/>.</summary>
    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    void Add(JournalEntry entry);
}

public interface ILedgerUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Saves; returns false (instead of throwing) when a unique or exclusion constraint refused it,
    /// i.e. someone else saved a clashing row at the same moment.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Holds the record until the transaction ends, so it is not approved while it is being corrected. Call before reading it.</summary>
    Task LockAsync<TEntity>(Guid id, CancellationToken cancellationToken)
        where TEntity : SharedKernel.Entity;

    /// <summary>Runs the work in one database transaction; commits only if the result is a success.</summary>
    Task<SharedKernel.Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<SharedKernel.Result<T>>> work, CancellationToken cancellationToken);
}

public interface ITaxCodeRepository
{
    Task<IReadOnlyList<TaxCode>> ListAsync(CancellationToken cancellationToken);

    Task<TaxCode?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(TaxCode taxCode);
}

public interface ICurrencyRepository
{
    Task<IReadOnlyList<Currency>> ListAsync(CancellationToken cancellationToken);

    Task<Currency?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<Currency?> GetBaseAsync(CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(Currency currency);
}

public interface IExchangeRateRepository
{
    Task<IReadOnlyList<ExchangeRate>> ListAsync(string? currencyCode, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<ExchangeRate?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Soft-deleted rows included: (currency, date) is unique in the table.</summary>
    Task<bool> ExistsAsync(string currencyCode, DateOnly rateDate, CancellationToken cancellationToken);

    /// <summary>Latest Approved rate on or before the date.</summary>
    Task<ExchangeRate?> GetEffectiveAsync(string currencyCode, DateOnly date, CancellationToken cancellationToken);

    void Add(ExchangeRate rate);
}

public interface ICustomerRepository
{
    Task<IReadOnlyList<Customer>> ListAsync(CancellationToken cancellationToken);

    Task<Customer?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(Customer customer);
}

public interface IArInvoiceRepository
{
    Task<IReadOnlyList<ArInvoice>> ListAsync(string? customerCode, bool openOnly, CancellationToken cancellationToken);

    Task<ArInvoice?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<IReadOnlyList<ArInvoice>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Row-locks the invoices (FOR UPDATE) so two receipts can't over-settle one. Call inside InTransactionAsync.</summary>
    Task<IReadOnlyList<ArInvoice>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>What the customer owes or will owe: unpaid posted invoices plus pending ones.</summary>
    Task<decimal> ExposureAsync(Guid customerId, Guid? exceptInvoiceId, CancellationToken cancellationToken);

    /// <summary>Includes rejected invoices (reads past any query filter).</summary>
    Task<ArInvoice?> FindByReferenceAsync(Guid customerId, string reference, CancellationToken cancellationToken);

    void Add(ArInvoice invoice);
}

public interface IArReceiptRepository
{
    Task<IReadOnlyList<ArReceipt>> ListAsync(string? customerCode, CancellationToken cancellationToken);

    Task<ArReceipt?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(ArReceipt receipt);
}

public interface IDocumentNumbers
{
    /// <summary>Next gap-free number for a series ("ar_invoice", "ar_receipt"). Call inside InTransactionAsync.</summary>
    Task<long> NextAsync(string series, CancellationToken cancellationToken);
}

public interface ISupplierRepository
{
    Task<IReadOnlyList<Supplier>> ListAsync(CancellationToken cancellationToken);

    Task<Supplier?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(Supplier supplier);
}

public interface IApBillRepository
{
    Task<IReadOnlyList<ApBill>> ListAsync(string? supplierCode, bool openOnly, CancellationToken cancellationToken);

    Task<ApBill?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApBill>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Row-locks the bills (FOR UPDATE) so two payments can't over-settle one. Call inside InTransactionAsync.</summary>
    Task<IReadOnlyList<ApBill>> LockAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<bool> SupplierInvoiceExistsAsync(Guid supplierId, string supplierInvoiceNumber, Guid? exceptBillId, CancellationToken cancellationToken);

    Task<ApBill?> FindBySupplierInvoiceAsync(Guid supplierId, string supplierInvoiceNumber, CancellationToken cancellationToken);

    void Add(ApBill bill);
}

public interface IApPaymentRepository
{
    Task<IReadOnlyList<ApPayment>> ListAsync(string? supplierCode, CancellationToken cancellationToken);

    Task<ApPayment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(ApPayment payment);
}

public interface IBankAccountRepository
{
    Task<IReadOnlyList<BankAccount>> ListAsync(CancellationToken cancellationToken);

    Task<BankAccount?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<BankAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    Task<bool> GlInUseAsync(string glAccountCode, CancellationToken cancellationToken);

    void Add(BankAccount bank);
}

public interface IBankEntryRepository
{
    /// <summary>For one account: also the transfers into it.</summary>
    Task<IReadOnlyList<BankEntry>> ListAsync(string? bankAccountCode, CancellationToken cancellationToken);

    Task<BankEntry?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(BankEntry entry);
}

public interface IBankStatementRepository
{
    /// <summary>
    /// Unmatched as of a day also counts a line matched to a journal dated after that day: on that day the books did not have it.
    /// </summary>
    Task<IReadOnlyList<BankStatementLine>> ListAsync(Guid bankAccountId, DateOnly? asOf, bool unmatchedOnly, bool track, CancellationToken cancellationToken);

    Task<BankStatementLine?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<decimal> BalanceAsync(Guid bankAccountId, DateOnly asOf, CancellationToken cancellationToken);

    Task<bool> JournalLineMatchedAsync(Guid journalLineId, CancellationToken cancellationToken);

    void AddRange(IEnumerable<BankStatementLine> lines);

    void Remove(BankStatementLine line);
}

/// <summary>Read side over journal lines on one GL account, for bank reconciliation.</summary>
public interface IBookLineQueries
{
    /// <summary>
    /// Lines on the account dated on or before <paramref name="asOf"/> and not on the statement by then (a cheque the bank paid
    /// later is still open on that day). All dates when null: lines not matched to any statement line.
    /// </summary>
    Task<IReadOnlyList<BookLine>> UnmatchedAsync(string glAccountCode, DateOnly? asOf, CancellationToken cancellationToken);

    Task<(BookLine Line, string AccountCode)?> GetAsync(Guid journalLineId, CancellationToken cancellationToken);

    Task<decimal> BalanceAsync(string glAccountCode, DateOnly asOf, CancellationToken cancellationToken);
}

public interface IBudgetRepository
{
    Task<IReadOnlyList<Budget>> ListAsync(CancellationToken cancellationToken);

    Task<Budget?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(Budget budget);
}

/// <summary>Debit and credit totals per account over a date range, from posted journal lines.</summary>
public interface IActualsQuery
{
    Task<IReadOnlyDictionary<Guid, (decimal Debit, decimal Credit)>> TotalsAsync(IReadOnlyCollection<Guid> accountIds, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

/// <summary>Debit/credit totals per account from journal lines; accounts with no lines in range are left out.</summary>
public interface IAccountBalanceQuery
{
    /// <param name="excludeYearEnd">Leave out year-end closing journals (for the P&amp;L).</param>
    Task<IReadOnlyList<AccountBalance>> BalancesAsync(DateOnly? start, DateOnly end, CancellationToken cancellationToken, bool excludeYearEnd = false);
}
