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

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
