using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class CustomerService(
    ICustomerRepository customers,
    ICurrencyRepository currencies,
    IAccountRepository accounts,
    ILedgerUnitOfWork unitOfWork,
    IValidator<CreateCustomerRequest> createValidator,
    IValidator<UpdateCustomerRequest> updateValidator) : ICustomerService, Contracts.ICustomerDirectory, Contracts.ICustomerList
{
    public async Task<Result> EnsureCustomerAsync(Contracts.EnsureCustomerCommand command, CancellationToken cancellationToken)
    {
        if (await customers.GetAsync(Normalize(command.Code), false, cancellationToken) is not null)
        {
            return Result.Success();
        }

        var created = await CreateAsync(new CreateCustomerRequest(command.Code, command.Name, command.CurrencyCode, command.ReceivableAccountCode, 0, null, null), cancellationToken);
        return created.IsSuccess || created.Error.Code == LedgerErrors.CustomerCodeTaken(command.Code).Code ? Result.Success() : Result.Failure(created.Error);
    }

    public async Task<IReadOnlyList<Contracts.CustomerName>> ListNamesAsync(CancellationToken cancellationToken) =>
        [.. (await customers.ListAsync(cancellationToken)).Select(c => new Contracts.CustomerName(c.Code, c.Name, c.IsActive, c.CurrencyCode))];

    public async Task<IReadOnlyList<CustomerDto>> ListAsync(CancellationToken cancellationToken) =>
        (await customers.ListAsync(cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<CustomerDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await customers.GetAsync(Normalize(code), false, cancellationToken) is { } c ? c.ToDto() : LedgerErrors.CustomerNotFound(code);

    public Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateCustomerRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, CreateAsync, cancellationToken);

    public async Task<Result<CustomerDto>> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = Customer.Create(request.Code, request.Name, request.CurrencyCode, request.ReceivableAccountCode, request.PaymentTermsDays, request.CreditLimit, request.TaxNumber, request.Email);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var customer = created.Value;
        if (await customers.CodeExistsAsync(customer.Code, cancellationToken))
        {
            return LedgerErrors.CustomerCodeTaken(customer.Code);
        }

        var currency = await currencies.GetAsync(customer.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(customer.CurrencyCode);
        }

        if (!currency.IsActive)
        {
            return LedgerErrors.CurrencyInactive(currency.Code);
        }

        var account = (await accounts.GetByCodesAsync([customer.ReceivableAccountCode], cancellationToken)).FirstOrDefault();
        if (account is null)
        {
            return LedgerErrors.AccountNotFound(customer.ReceivableAccountCode);
        }

        if (!account.IsActive)
        {
            return LedgerErrors.AccountInactive(account.Code);
        }

        if (account.Type != AccountType.Asset)
        {
            return LedgerErrors.AccountWrongType(account.Code, nameof(AccountType.Asset));
        }

        customers.Add(customer);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? customer.ToDto() : LedgerErrors.CustomerCodeTaken(customer.Code);
    }

    public async Task<Result<CustomerDto>> UpdateAsync(string code, UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await ChangeAsync(code, c => c.Update(request.Name, request.PaymentTermsDays, request.CreditLimit, request.TaxNumber, request.Email), cancellationToken);
    }

    public Task<Result<CustomerDto>> ActivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Activate(), cancellationToken);

    public Task<Result<CustomerDto>> DeactivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Deactivate(), cancellationToken);

    private async Task<Result<CustomerDto>> ChangeAsync(string code, Func<Customer, Result> change, CancellationToken cancellationToken)
    {
        var customer = await customers.GetAsync(Normalize(code), true, cancellationToken);
        if (customer is null)
        {
            return LedgerErrors.CustomerNotFound(code);
        }

        var changed = change(customer);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
