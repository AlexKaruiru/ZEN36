using FluentValidation;
using FluentValidation.Results;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Validators;

// Shape checks on requests. Business rules (balance, one-sided lines) live in the Domain.
public sealed class CreateAccountRequestValidator : AbstractValidator<CreateAccountRequest>
{
    public CreateAccountRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
    }
}

public sealed class CreateFiscalPeriodRequestValidator : AbstractValidator<CreateFiscalPeriodRequest>
{
    public CreateFiscalPeriodRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.EndDate).NotEmpty();
    }
}

public sealed class CreatePostingRuleRequestValidator : AbstractValidator<CreatePostingRuleRequest>
{
    public CreatePostingRuleRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).SetValidator(new PostingRuleLineRequestValidator());
    }
}

public sealed class UpdatePostingRuleRequestValidator : AbstractValidator<UpdatePostingRuleRequest>
{
    public UpdatePostingRuleRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).SetValidator(new PostingRuleLineRequestValidator());
    }
}

public sealed class PostingRuleLineRequestValidator : AbstractValidator<PostingRuleLineRequest>
{
    public PostingRuleLineRequestValidator()
    {
        RuleFor(x => x.Side).IsInEnum();
        RuleFor(x => x.AccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.AmountKey).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Memo).MaximumLength(200);
    }
}

public sealed class PostByRuleRequestValidator : AbstractValidator<PostByRuleRequest>
{
    public PostByRuleRequestValidator()
    {
        RuleFor(x => x.RuleCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Amounts).NotNull();
    }
}

public sealed class PostJournalRequestValidator : AbstractValidator<PostJournalRequest>
{
    public PostJournalRequestValidator()
    {
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.AccountId).NotEmpty();
            line.RuleFor(l => l.Debit).GreaterThanOrEqualTo(0);
            line.RuleFor(l => l.Credit).GreaterThanOrEqualTo(0);
            line.RuleFor(l => l.Memo).MaximumLength(500);
        });
    }
}

public sealed class ReverseJournalRequestValidator : AbstractValidator<ReverseJournalRequest>
{
    public ReverseJournalRequestValidator() => RuleFor(x => x.Description).MaximumLength(500);
}

public sealed class CreateTaxCodeRequestValidator : AbstractValidator<CreateTaxCodeRequest>
{
    public CreateTaxCodeRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Rate).InclusiveBetween(0m, 100m);
        RuleFor(x => x.OutputAccountCode).MaximumLength(20);
        RuleFor(x => x.InputAccountCode).MaximumLength(20);
    }
}

public sealed class UpdateTaxCodeRequestValidator : AbstractValidator<UpdateTaxCodeRequest>
{
    public UpdateTaxCodeRequestValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
}

public sealed class CreateCurrencyRequestValidator : AbstractValidator<CreateCurrencyRequest>
{
    public CreateCurrencyRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().Length(3);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DecimalPlaces).InclusiveBetween(0, 4);
    }
}

public sealed class CreateExchangeRateRequestValidator : AbstractValidator<CreateExchangeRateRequest>
{
    public CreateExchangeRateRequestValidator()
    {
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Rate).GreaterThan(0m);
    }
}

public sealed class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.ReceivableAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.TaxNumber).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(200).Matches(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+$").When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("The e-mail address is not complete.");
    }
}

public sealed class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
{
    public UpdateCustomerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365);
        RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.TaxNumber).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(200).Matches(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+$").When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("The e-mail address is not complete.");
    }
}

public sealed class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    public CreateInvoiceRequestValidator()
    {
        RuleFor(x => x.CustomerCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
            l.RuleFor(x => x.IncomeAccountCode).NotEmpty().MaximumLength(20);
            l.RuleFor(x => x.Quantity).GreaterThan(0m);
            l.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);
            l.RuleFor(x => x.TaxCode).MaximumLength(20);
        });
    }
}

public sealed class CreateReceiptRequestValidator : AbstractValidator<CreateReceiptRequest>
{
    public CreateReceiptRequestValidator()
    {
        RuleFor(x => x.CustomerCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.BankAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Reference).MaximumLength(50);
    }
}

public sealed class CreateSupplierRequestValidator : AbstractValidator<CreateSupplierRequest>
{
    public CreateSupplierRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.PayableAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365);
        RuleFor(x => x.TaxNumber).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(200).Matches(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+$").When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("The e-mail address is not complete.");
    }
}

public sealed class UpdateSupplierRequestValidator : AbstractValidator<UpdateSupplierRequest>
{
    public UpdateSupplierRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365);
        RuleFor(x => x.TaxNumber).MaximumLength(30);
        RuleFor(x => x.Email).MaximumLength(200).Matches(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+$").When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("The e-mail address is not complete.");
    }
}

public sealed class CreateBillRequestValidator : AbstractValidator<CreateBillRequest>
{
    public CreateBillRequestValidator()
    {
        RuleFor(x => x.SupplierCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.SupplierInvoiceNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
            l.RuleFor(x => x.ExpenseAccountCode).NotEmpty().MaximumLength(20);
            l.RuleFor(x => x.Quantity).GreaterThan(0m);
            l.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);
            l.RuleFor(x => x.TaxCode).MaximumLength(20);
        });
    }
}

public sealed class SaveTradeNoteRequestValidator : AbstractValidator<SaveTradeNoteRequest>
{
    public SaveTradeNoteRequestValidator()
    {
        RuleFor(x => x.PartyCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.PartyNumber).MaximumLength(50);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
            l.RuleFor(x => x.AccountCode).NotEmpty().MaximumLength(20);
            l.RuleFor(x => x.Quantity).GreaterThan(0m);
            l.RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0m);
            l.RuleFor(x => x.TaxCode).MaximumLength(20);
        });
    }
}

public sealed class UseCreditRequestValidator : AbstractValidator<UseCreditRequest>
{
    public UseCreditRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Allocations).NotEmpty();
        RuleForEach(x => x.Allocations).ChildRules(a => a.RuleFor(x => x.Amount).GreaterThan(0m));
    }
}

public sealed class SaveRefundRequestValidator : AbstractValidator<SaveRefundRequest>
{
    public SaveRefundRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.BankAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Reference).MaximumLength(50);
    }
}

public sealed class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.SupplierCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.BankAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Reference).MaximumLength(50);
    }
}

public sealed class CreateBankAccountRequestValidator : AbstractValidator<CreateBankAccountRequest>
{
    public CreateBankAccountRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BankName).MaximumLength(100);
        RuleFor(x => x.AccountNumberLast4).MaximumLength(4);
        RuleFor(x => x.GlAccountCode).NotEmpty().MaximumLength(20);
    }
}

public sealed class UpdateBankAccountRequestValidator : AbstractValidator<UpdateBankAccountRequest>
{
    public UpdateBankAccountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BankName).MaximumLength(100);
        RuleFor(x => x.AccountNumberLast4).MaximumLength(4);
    }
}

public sealed class CreateBankEntryRequestValidator : AbstractValidator<CreateBankEntryRequest>
{
    public CreateBankEntryRequestValidator()
    {
        RuleFor(x => x.BankAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.CounterAccountCode).MaximumLength(20);
        RuleFor(x => x.ToBankAccountCode).MaximumLength(20);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Reference).MaximumLength(50);
    }
}

public sealed class ImportStatementRequestValidator : AbstractValidator<ImportStatementRequest>
{
    public ImportStatementRequestValidator()
    {
        RuleFor(x => x.Lines).NotEmpty().Must(l => l.Count <= 5000).WithMessage("At most 5000 lines per import.");
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
            l.RuleFor(x => x.Reference).MaximumLength(50);
            l.RuleFor(x => x.Amount).NotEqual(0m);
        });
    }
}

public sealed class CreateBudgetRequestValidator : AbstractValidator<CreateBudgetRequest>
{
    public CreateBudgetRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Months).InclusiveBetween(1, 24);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l.Count <= 2000).WithMessage("At most 2000 account lines.");
        RuleForEach(x => x.Lines).SetValidator(new BudgetLineRequestValidator());
    }
}

public sealed class UpdateBudgetRequestValidator : AbstractValidator<UpdateBudgetRequest>
{
    public UpdateBudgetRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l.Count <= 2000).WithMessage("At most 2000 account lines.");
        RuleForEach(x => x.Lines).SetValidator(new BudgetLineRequestValidator());
    }
}

public sealed class BudgetLineRequestValidator : AbstractValidator<BudgetLineRequest>
{
    public BudgetLineRequestValidator()
    {
        RuleFor(x => x.AccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x).Must(l => (l.Amounts is null) != (l.Total is null)).WithMessage("Give either amounts or total, not both.");
        RuleFor(x => x.Total).GreaterThanOrEqualTo(0m);
    }
}

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
