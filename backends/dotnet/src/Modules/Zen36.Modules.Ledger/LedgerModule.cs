using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Services;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.Modules.Ledger.Infrastructure.Repositories.Ef;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Ledger;

/// <summary>Registers the Ledger (licence code "fin"). Only called when the licence enables it.</summary>
public sealed class LedgerModule : IModule
{
    public string Code => "fin";

    public string Name => "Finance and accounting";

    /// <summary>Same as modules/fin.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "fin.accounts.view", "fin.accounts.edit", "fin.journals.post", "fin.journals.reverse", "fin.reports.view",
        "fin.ar.view", "fin.ar.edit", "fin.ar.approve", "fin.ap.view", "fin.ap.edit",
        "fin.ap.approve", "fin.bank.view", "fin.bank.edit", "fin.bank.approve", "fin.budgets.view",
        "fin.budgets.edit", "fin.budgets.approve", "fin.setup.edit", "fin.setup.approve", "fin.periods.close",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        .. new[]
        {
            Budget.RecordType, BankEntry.RecordType, ExchangeRate.RecordType, TaxCode.RecordType, PostingRule.RecordType, ArInvoice.RecordType, ArReceipt.RecordType,
            ApBill.RecordType, ApPayment.RecordType, ArCreditNote.RecordType, ApDebitNote.RecordType, ArRefund.RecordType, ApRefund.RecordType,
        }.Select(Setting.Approval),
        Setting.Account("Ledger:RealizedFxAccountCode", "Income", "Expense"),
        Setting.Account("Ledger:RetainedEarningsAccountCode", "Equity"),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<ArInvoice>("fin.ar.approve", "/ledger/receivables/invoices/:id", ArInvoice.RecordType, r => r.Number, about: r => r.CustomerCode, party: PartyKinds.Customer, amount: r => (r.GrossTotal, r.CurrencyCode)),
        ApprovalNotice.For<ArReceipt>("fin.ar.approve", "/ledger/receivables/receipts/:id", ArReceipt.RecordType, r => r.Number, about: r => r.CustomerCode, party: PartyKinds.Customer, amount: r => (r.Amount, r.CurrencyCode)),
        ApprovalNotice.For<ApBill>("fin.ap.approve", "/ledger/payables/bills/:id", ApBill.RecordType, r => r.Number, about: r => r.SupplierCode, party: PartyKinds.Supplier, amount: r => (r.GrossTotal, r.CurrencyCode)),
        ApprovalNotice.For<ApPayment>("fin.ap.approve", "/ledger/payables/payments/:id", ApPayment.RecordType, r => r.Number, about: r => r.SupplierCode, party: PartyKinds.Supplier, amount: r => (r.Amount, r.CurrencyCode)),
        ApprovalNotice.For<ArCreditNote>("fin.ar.approve", "/ledger/receivables/credit-notes/:id", ArCreditNote.RecordType, r => r.Number, about: r => r.PartyCode, party: PartyKinds.Customer, amount: r => (r.GrossTotal, r.CurrencyCode)),
        ApprovalNotice.For<ArRefund>("fin.ar.approve", "/ledger/receivables/refunds/:id", ArRefund.RecordType, r => r.Number, about: r => r.PartyCode, party: PartyKinds.Customer, amount: r => (r.Amount, r.CurrencyCode)),
        ApprovalNotice.For<ApDebitNote>("fin.ap.approve", "/ledger/payables/debit-notes/:id", ApDebitNote.RecordType, r => r.Number, about: r => r.PartyCode, party: PartyKinds.Supplier, amount: r => (r.GrossTotal, r.CurrencyCode)),
        ApprovalNotice.For<ApRefund>("fin.ap.approve", "/ledger/payables/refunds/:id", ApRefund.RecordType, r => r.Number, about: r => r.PartyCode, party: PartyKinds.Supplier, amount: r => (r.Amount, r.CurrencyCode)),
        ApprovalNotice.For<BankEntry>("fin.bank.approve", "/ledger/bank/entries/:id", BankEntry.RecordType, r => r.Number, about: r => r.Description, amount: r => (r.Amount, null)),
        ApprovalNotice.For<Budget>("fin.budgets.approve", "/ledger/budgets/:code", Budget.RecordType, b => b.Code, b => b.Code, about: b => b.Name),
        ApprovalNotice.For<ExchangeRate>("fin.setup.approve", "/ledger/setup/currencies", ExchangeRate.RecordType, r => $"{r.CurrencyCode} {r.RateDate:yyyy-MM-dd}"),
        ApprovalNotice.For<TaxCode>("fin.setup.approve", "/ledger/setup/tax-codes/:code", TaxCode.RecordType, c => c.Code, c => c.Code, about: c => c.Name),
        ApprovalNotice.For<PostingRule>("fin.setup.approve", "/ledger/setup/posting-rules/:code", PostingRule.RecordType, r => r.Code, r => r.Code, about: r => r.Description),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<LedgerDbContext>(configuration);
        services.Configure<LedgerOptions>(configuration.GetSection(LedgerOptions.SectionName));

        services.AddScoped<IAccountRepository, EfAccountRepository>();
        services.AddScoped<IJournalRepository, EfJournalRepository>();
        services.AddScoped<IFiscalPeriodRepository, EfFiscalPeriodRepository>();
        services.AddScoped<IPostingRuleRepository, EfPostingRuleRepository>();
        services.AddScoped<ITaxCodeRepository, EfTaxCodeRepository>();
        services.AddScoped<ICurrencyRepository, EfCurrencyRepository>();
        services.AddScoped<IExchangeRateRepository, EfExchangeRateRepository>();
        services.AddScoped<ICustomerRepository, EfCustomerRepository>();
        services.AddScoped<IArInvoiceRepository, EfArInvoiceRepository>();
        services.AddScoped<IArReceiptRepository, EfArReceiptRepository>();
        services.AddScoped<IDocumentNumbers, EfDocumentNumbers>();
        services.AddScoped<ISupplierRepository, EfSupplierRepository>();
        services.AddScoped<IApBillRepository, EfApBillRepository>();
        services.AddScoped<IApPaymentRepository, EfApPaymentRepository>();
        services.AddScoped<ITradeCreditRepository, EfTradeCreditRepository>();
        services.AddScoped<IBankAccountRepository, EfBankAccountRepository>();
        services.AddScoped<IBankEntryRepository, EfBankEntryRepository>();
        services.AddScoped<IBankStatementRepository, EfBankStatementRepository>();
        services.AddScoped<IBookLineQueries, EfBookLineQueries>();
        services.AddScoped<IBudgetRepository, EfBudgetRepository>();
        services.AddScoped<IActualsQuery, EfActualsQuery>();
        services.AddScoped<IAccountBalanceQuery, EfAccountBalanceQuery>();
        services.AddScoped<ILedgerUnitOfWork, EfLedgerUnitOfWork>();
        services.AddScoped<Contracts.ITaxRegister, EfTaxRegister>();

        services.AddScoped<AccountService>();
        services.AddScoped<IAccountService>(sp => sp.GetRequiredService<AccountService>());
        services.AddScoped<IChartOfAccounts>(sp => sp.GetRequiredService<AccountService>());
        services.AddScoped<IAccountList>(sp => sp.GetRequiredService<AccountService>());
        services.AddScoped<ISettingChoices, AccountSettingChoices>();
        services.AddScoped<ISettingChoices, CurrencySettingChoices>();
        services.AddScoped<IFiscalPeriodService, FiscalPeriodService>();
        services.AddScoped<IPostingRuleService, PostingRuleService>();
        services.AddScoped<TaxCodeService>();
        services.AddScoped<ITaxCodeService>(sp => sp.GetRequiredService<TaxCodeService>());
        services.AddScoped<ITaxService>(sp => sp.GetRequiredService<TaxCodeService>());
        services.AddScoped<IPartyNames, PartyNames>();
        services.AddScoped<ITaxCodeList>(sp => sp.GetRequiredService<TaxCodeService>());
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<ExchangeRateService>();
        services.AddScoped<IExchangeRateAdminService>(sp => sp.GetRequiredService<ExchangeRateService>());
        services.AddScoped<IExchangeRateService>(sp => sp.GetRequiredService<ExchangeRateService>());
        services.AddScoped<IBaseCurrency>(sp => sp.GetRequiredService<ExchangeRateService>());
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<Contracts.ICustomerDirectory>(sp => (CustomerService)sp.GetRequiredService<ICustomerService>());
        services.AddScoped<Contracts.ICustomerList>(sp => (CustomerService)sp.GetRequiredService<ICustomerService>());
        services.AddScoped<ArInvoiceService>();
        services.AddScoped<IArInvoiceService>(sp => sp.GetRequiredService<ArInvoiceService>());
        services.AddScoped<IReceivablesService>(sp => sp.GetRequiredService<ArInvoiceService>());
        services.AddScoped<IArReceiptService, ArReceiptService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IImportTarget>(sp => new ImportTarget<CreateAccountRequest>("accounts", sp.GetRequiredService<IAccountService>().ImportAsync));
        services.AddScoped<IImportTarget>(sp => new ImportTarget<CreateCustomerRequest>("customers", sp.GetRequiredService<ICustomerService>().ImportAsync));
        services.AddScoped<IImportTarget>(sp => new ImportTarget<CreateSupplierRequest>("suppliers", sp.GetRequiredService<ISupplierService>().ImportAsync));
        services.AddScoped<ISupplierList>(sp => (SupplierService)sp.GetRequiredService<ISupplierService>());
        services.AddScoped<ApBillService>();
        services.AddScoped<IApBillService>(sp => sp.GetRequiredService<ApBillService>());
        services.AddScoped<IPayablesService>(sp => sp.GetRequiredService<ApBillService>());
        services.AddScoped<IApPaymentService, ApPaymentService>();
        services.AddScoped<TradeNoteService>();
        services.AddScoped<ITradeNoteService>(sp => sp.GetRequiredService<TradeNoteService>());
        services.AddScoped<ITradeNoteBooking>(sp => sp.GetRequiredService<TradeNoteService>());
        services.AddScoped<ITradeCreditService, TradeCreditService>();
        services.AddScoped<IBankService, BankService>();
        services.AddScoped<IBankReconciliationService, BankReconciliationService>();
        services.AddScoped<IFinancialReportService, FinancialReportService>();
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, LedgerReportSource>();
        services.AddScoped<BudgetService>();
        services.AddScoped<IBudgetAdminService>(sp => sp.GetRequiredService<BudgetService>());
        services.AddScoped<IBudgetService>(sp => sp.GetRequiredService<BudgetService>());
        services.AddScoped<JournalService>();
        services.AddScoped<IJournalService>(sp => sp.GetRequiredService<JournalService>());
        services.AddScoped<IPostingService>(sp => sp.GetRequiredService<JournalService>());

        services.AddValidatorsFromAssemblyContaining<LedgerModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/ledger/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(LedgerModule).Assembly, LedgerDbContext.SchemaName, cancellationToken);
}
