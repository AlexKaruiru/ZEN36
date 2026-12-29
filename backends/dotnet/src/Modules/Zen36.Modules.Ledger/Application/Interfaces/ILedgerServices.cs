using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Interfaces;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<AccountDto>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateAccountRequest> request, CancellationToken cancellationToken);
}

public interface IPostingRuleService
{
    Task<IReadOnlyList<PostingRuleDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> CreateAsync(CreatePostingRuleRequest request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> UpdateAsync(string code, UpdatePostingRuleRequest request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}

public interface IFiscalPeriodService
{
    Task<IReadOnlyList<FiscalPeriodDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> CreateAsync(CreateFiscalPeriodRequest request, CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> CloseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> ReopenAsync(Guid id, CancellationToken cancellationToken);
}

public interface IJournalService
{
    Task<IReadOnlyList<JournalSummaryDto>> ListAsync(JournalFilter filter, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> PostAsync(PostJournalRequest request, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> PostByRuleAsync(PostByRuleRequest request, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> ReverseAsync(Guid id, ReverseJournalRequest request, CancellationToken cancellationToken);
}

public interface ITaxCodeService
{
    Task<IReadOnlyList<TaxCodeDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> CreateAsync(CreateTaxCodeRequest request, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> UpdateAsync(string code, UpdateTaxCodeRequest request, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> ActivateAsync(string code, CancellationToken cancellationToken);

    Task<Result<TaxCodeDto>> DeactivateAsync(string code, CancellationToken cancellationToken);

    Task<Result<TaxCalculationDto>> CalculateAsync(string code, CalculateTaxRequest request, CancellationToken cancellationToken);
}

public interface ICurrencyService
{
    Task<IReadOnlyList<CurrencyDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<CurrencyDto>> CreateAsync(CreateCurrencyRequest request, CancellationToken cancellationToken);

    Task<Result<CurrencyDto>> ActivateAsync(string code, CancellationToken cancellationToken);

    Task<Result<CurrencyDto>> DeactivateAsync(string code, CancellationToken cancellationToken);
}

public interface IExchangeRateAdminService
{
    Task<IReadOnlyList<ExchangeRateDto>> ListAsync(string? currencyCode, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<Result<ExchangeRateDto>> CreateAsync(CreateExchangeRateRequest request, CancellationToken cancellationToken);

    Task<Result<ExchangeRateDto>> CorrectAsync(Guid id, CorrectExchangeRateRequest request, CancellationToken cancellationToken);

    Task<Result<ExchangeRateDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ExchangeRateDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ExchangeRateDto>> ReturnAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ConversionDto>> ConvertAsync(ConvertRequest request, CancellationToken cancellationToken);
}

public interface ICustomerService
{
    Task<IReadOnlyList<CustomerDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<CustomerDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<CustomerDto>> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateCustomerRequest> request, CancellationToken cancellationToken);

    Task<Result<CustomerDto>> UpdateAsync(string code, UpdateCustomerRequest request, CancellationToken cancellationToken);

    Task<Result<CustomerDto>> ActivateAsync(string code, CancellationToken cancellationToken);

    Task<Result<CustomerDto>> DeactivateAsync(string code, CancellationToken cancellationToken);
}

public interface IArInvoiceService
{
    Task<IReadOnlyList<InvoiceDto>> ListAsync(string? customerCode, bool openOnly, CancellationToken cancellationToken);

    Task<Result<InvoiceDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<InvoiceDto>> CreateAsync(CreateInvoiceRequest request, CancellationToken cancellationToken);

    Task<Result<InvoiceDto>> CorrectAsync(Guid id, CreateInvoiceRequest request, CancellationToken cancellationToken);

    Task<Result<InvoiceDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<InvoiceDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<IReadOnlyList<AgingRowDto>> AgingAsync(DateOnly? asOf, CancellationToken cancellationToken);
}

public interface IArReceiptService
{
    Task<IReadOnlyList<ReceiptDto>> ListAsync(string? customerCode, CancellationToken cancellationToken);

    Task<Result<ReceiptDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ReceiptDto>> CreateAsync(CreateReceiptRequest request, CancellationToken cancellationToken);

    Task<Result<ReceiptDto>> CorrectAsync(Guid id, CreateReceiptRequest request, CancellationToken cancellationToken);

    Task<Result<ReceiptDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ReceiptDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}

public interface ISupplierService
{
    Task<IReadOnlyList<SupplierDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<SupplierDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<SupplierDto>> CreateAsync(CreateSupplierRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateSupplierRequest> request, CancellationToken cancellationToken);

    Task<Result<SupplierDto>> UpdateAsync(string code, UpdateSupplierRequest request, CancellationToken cancellationToken);

    Task<Result<SupplierDto>> ActivateAsync(string code, CancellationToken cancellationToken);

    Task<Result<SupplierDto>> DeactivateAsync(string code, CancellationToken cancellationToken);
}

public interface IApBillService
{
    Task<IReadOnlyList<BillDto>> ListAsync(string? supplierCode, bool openOnly, CancellationToken cancellationToken);

    Task<Result<BillDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BillDto>> CreateAsync(CreateBillRequest request, CancellationToken cancellationToken);

    Task<Result<BillDto>> CorrectAsync(Guid id, CreateBillRequest request, CancellationToken cancellationToken);

    Task<Result<BillDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<BillDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApAgingRowDto>> AgingAsync(DateOnly? asOf, CancellationToken cancellationToken);
}

public interface IApPaymentService
{
    Task<IReadOnlyList<PaymentDto>> ListAsync(string? supplierCode, CancellationToken cancellationToken);

    Task<Result<PaymentDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PaymentDto>> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken);

    Task<Result<PaymentDto>> CorrectAsync(Guid id, CreatePaymentRequest request, CancellationToken cancellationToken);

    Task<Result<PaymentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PaymentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}

public interface IBankService
{
    Task<IReadOnlyList<BankAccountDto>> ListAccountsAsync(CancellationToken cancellationToken);

    Task<Result<BankAccountDto>> GetAccountAsync(string code, CancellationToken cancellationToken);

    Task<Result<BankAccountDto>> CreateAccountAsync(CreateBankAccountRequest request, CancellationToken cancellationToken);

    Task<Result<BankAccountDto>> UpdateAccountAsync(string code, UpdateBankAccountRequest request, CancellationToken cancellationToken);

    Task<Result<BankAccountDto>> ActivateAccountAsync(string code, CancellationToken cancellationToken);

    Task<Result<BankAccountDto>> DeactivateAccountAsync(string code, CancellationToken cancellationToken);

    Task<IReadOnlyList<BankEntryDto>> ListEntriesAsync(string? bankAccountCode, CancellationToken cancellationToken);

    Task<Result<BankEntryDto>> GetEntryAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BankEntryDto>> CreateEntryAsync(CreateBankEntryRequest request, CancellationToken cancellationToken);

    Task<Result<BankEntryDto>> CorrectEntryAsync(Guid id, CreateBankEntryRequest request, CancellationToken cancellationToken);

    Task<Result<BankEntryDto>> ApproveEntryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<BankEntryDto>> RejectEntryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);
}

public interface IBankReconciliationService
{
    Task<Result<IReadOnlyList<StatementLineDto>>> ListStatementAsync(string bankAccountCode, bool unmatchedOnly, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<StatementLineDto>>> ImportStatementAsync(string bankAccountCode, ImportStatementRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteStatementLineAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<StatementLineDto>> MatchAsync(Guid statementLineId, MatchRequest request, CancellationToken cancellationToken);

    Task<Result<StatementLineDto>> UnmatchAsync(Guid statementLineId, CancellationToken cancellationToken);

    Task<Result<AutoMatchDto>> AutoMatchAsync(string bankAccountCode, CancellationToken cancellationToken);

    Task<Result<ReconciliationDto>> ReconciliationAsync(string bankAccountCode, DateOnly? asOf, CancellationToken cancellationToken);
}

public interface IBudgetAdminService
{
    Task<IReadOnlyList<BudgetDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<BudgetDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<BudgetDto>> CreateAsync(CreateBudgetRequest request, CancellationToken cancellationToken);

    Task<Result<BudgetDto>> UpdateAsync(string code, UpdateBudgetRequest request, CancellationToken cancellationToken);

    Task<Result<BudgetDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<BudgetDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<BudgetDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<BudgetVsActualDto>> VsActualAsync(string code, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);
}

public interface IFinancialReportService
{
    Task<Result<TrialBalanceDto>> TrialBalanceAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<Result<ProfitAndLossDto>> ProfitAndLossAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<BalanceSheetDto> BalanceSheetAsync(DateOnly? asOf, CancellationToken cancellationToken);

    Task<Result<YearEndCloseDto>> PreviewYearEndAsync(DateOnly yearEnd, CancellationToken cancellationToken);

    Task<Result<YearEndCloseDto>> CloseYearAsync(YearEndCloseRequest request, CancellationToken cancellationToken);
}
