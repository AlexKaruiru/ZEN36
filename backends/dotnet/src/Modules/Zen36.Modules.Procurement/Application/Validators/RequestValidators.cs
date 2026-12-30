using FluentValidation;
using FluentValidation.Results;
using Zen36.Modules.Procurement.Application.Dtos;
using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Procurement.Application.Validators;

// Shape and length checks only; business rules live in the domain.
public sealed class CreatePurchaseOrderRequestValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    public CreatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.SupplierCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.WarehouseCode).MaximumLength(30);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= PurchaseOrder.MaxLines);
    }
}

public sealed class CreateGoodsReceiptRequestValidator : AbstractValidator<CreateGoodsReceiptRequest>
{
    public CreateGoodsReceiptRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(line => line.RuleForEach(l => l.Batches).NotNull());
    }
}

public sealed class CreateSupplierInvoiceRequestValidator : AbstractValidator<CreateSupplierInvoiceRequest>
{
    public CreateSupplierInvoiceRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.SupplierInvoiceNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Lines).NotEmpty();
    }
}

public sealed class CreatePurchaseReturnRequestValidator : AbstractValidator<CreatePurchaseReturnRequest>
{
    public CreatePurchaseReturnRequestValidator()
    {
        RuleFor(x => x.ReceiptId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotEmpty();
    }
}

public sealed class CreateLandedCostRequestValidator : AbstractValidator<CreateLandedCostRequest>
{
    public CreateLandedCostRequestValidator()
    {
        RuleFor(x => x.ReceiptIds).NotEmpty().Must(r => r is null || r.Count <= LandedCost.MaxReceipts);
        RuleFor(x => x.Costs).NotEmpty().Must(c => c is null || c.Count <= LandedCost.MaxCosts);
        RuleForEach(x => x.Costs).NotNull();
    }
}

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
