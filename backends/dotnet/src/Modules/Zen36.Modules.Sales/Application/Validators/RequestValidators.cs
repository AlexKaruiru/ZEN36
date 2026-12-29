using FluentValidation;
using FluentValidation.Results;
using Zen36.Modules.Sales.Application.Dtos;
using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Application.Validators;

// Shape and length checks only; business rules live in the domain.
public sealed class CreateSalesOrderRequestValidator : AbstractValidator<CreateSalesOrderRequest>
{
    public CreateSalesOrderRequestValidator()
    {
        RuleFor(x => x.CustomerCode).NotEmpty().MaximumLength(20);
        RuleFor(x => x.WarehouseCode).MaximumLength(30);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= SalesOrder.MaxLines);
    }
}

public sealed class CreateSalesQuoteRequestValidator : AbstractValidator<CreateSalesQuoteRequest>
{
    public CreateSalesQuoteRequestValidator()
    {
        RuleFor(x => x.CustomerCode).MaximumLength(20);
        RuleFor(x => x.CustomerName).MaximumLength(200);
        RuleFor(x => x.Reference).MaximumLength(50);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty().Must(l => l is null || l.Count <= SalesOrder.MaxLines);
    }
}

public sealed class CreateDeliveryRequestValidator : AbstractValidator<CreateDeliveryRequest>
{
    public CreateDeliveryRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Lines).NotEmpty();
    }
}

public sealed class CreateSalesInvoiceRequestValidator : AbstractValidator<CreateSalesInvoiceRequest>
{
    public CreateSalesInvoiceRequestValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
    }
}

public sealed class CreateSalesReturnRequestValidator : AbstractValidator<CreateSalesReturnRequest>
{
    public CreateSalesReturnRequestValidator()
    {
        RuleFor(x => x.DeliveryId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Lines).NotEmpty();
    }
}

internal static class ValidationExtensions
{
    public static Error ToError(this ValidationResult result) =>
        Error.Validation("request.invalid", "The request is not valid.", result.ToDictionary().AsReadOnly());
}
