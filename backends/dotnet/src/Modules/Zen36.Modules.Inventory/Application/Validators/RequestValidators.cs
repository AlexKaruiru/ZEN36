using FluentValidation;
using FluentValidation.Results;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Application.Validators;

// Shape and length checks only; business rules live in the domain.
public sealed class CreateWarehouseRequestValidator : AbstractValidator<CreateWarehouseRequest>
{
    public CreateWarehouseRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed class CreateItemRequestValidator : AbstractValidator<CreateItemRequest>
{
    public CreateItemRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.InventoryAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.AdjustmentAccountCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.ReorderLevel).GreaterThanOrEqualTo(0m).When(x => x.ReorderLevel is not null);
    }
}

public sealed class CreateStockDocumentRequestValidator : AbstractValidator<CreateStockDocumentRequest>
{
    public CreateStockDocumentRequestValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.WarehouseCode).NotEmpty().MaximumLength(30);
        RuleFor(x => x.ToWarehouseCode).MaximumLength(30);
        RuleFor(x => x.ContraAccountCode).MaximumLength(20);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= StockDocument.MaxLines);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemCode).NotEmpty().MaximumLength(30);
            line.RuleFor(l => l.Quantity).GreaterThanOrEqualTo(0m);
            line.RuleForEach(l => l.Batches).NotNull();
        });
    }
}

public sealed class CreateArrivalRequestValidator : AbstractValidator<CreateArrivalRequest>
{
    public CreateArrivalRequestValidator()
    {
        RuleFor(x => x.WarehouseCode).MaximumLength(30);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= StockDocument.MaxLines);
        RuleForEach(x => x.Lines).NotNull().ChildRules(line =>
        {
            line.RuleFor(l => l.ItemCode).NotEmpty().MaximumLength(30);
            line.RuleForEach(l => l.Batches).NotNull();
        });
    }
}

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
