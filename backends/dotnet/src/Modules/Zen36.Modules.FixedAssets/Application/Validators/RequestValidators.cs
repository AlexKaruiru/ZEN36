using FluentValidation;
using FluentValidation.Results;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Application.Validators;

// Shape and length checks only; business rules live in the domain.
public sealed class CreateAssetCategoryRequestValidator : AbstractValidator<CreateAssetCategoryRequest>
{
    public CreateAssetCategoryRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Method).IsInEnum();
    }
}

public sealed class CreateAssetRequestValidator : AbstractValidator<CreateAssetRequest>
{
    public CreateAssetRequestValidator()
    {
        RuleFor(x => x.CategoryCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Location).MaximumLength(100);
        RuleFor(x => x.SerialNumber).MaximumLength(100);
        RuleFor(x => x.Terms).NotNull();
        RuleFor(x => x.Terms.FundingAccountCode).NotEmpty().MaximumLength(20).When(x => x.Terms is not null);
    }
}

public sealed class CreateDisposalRequestValidator : AbstractValidator<CreateDisposalRequest>
{
    public CreateDisposalRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Proceeds).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.ProceedsAccountCode).MaximumLength(20);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
    }
}

public sealed class CreateAdjustmentRequestValidator : AbstractValidator<CreateAdjustmentRequest>
{
    public CreateAdjustmentRequestValidator()
    {
        RuleFor(x => x.AssetId).NotEmpty();
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.ContraAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
    }
}

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
