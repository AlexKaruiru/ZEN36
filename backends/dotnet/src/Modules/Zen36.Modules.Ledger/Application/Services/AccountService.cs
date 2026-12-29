using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class AccountService(
    IAccountRepository accounts,
    ILedgerUnitOfWork unitOfWork,
    IValidator<CreateAccountRequest> validator) : IAccountService, IChartOfAccounts, IAccountList
{
    async Task<IReadOnlyList<LedgerAccountInfo>> IAccountList.ListActiveAsync(CancellationToken cancellationToken) =>
        (await accounts.ListAsync(cancellationToken)).Where(a => a.IsActive).Select(a => new LedgerAccountInfo(a.Code, a.Name, a.Type.ToString(), true)).ToList();

    async Task<IReadOnlyList<LedgerAccountInfo>> IChartOfAccounts.GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
        (await accounts.GetByCodesAsync(codes, cancellationToken)).Select(a => new LedgerAccountInfo(a.Code, a.Name, a.Type.ToString(), a.IsActive)).ToList();

    public async Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken) =>
        (await accounts.ListAsync(cancellationToken)).Select(a => a.ToDto()).ToList();

    public Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateAccountRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, CreateAsync, cancellationToken);

    public async Task<Result<AccountDto>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        if (await accounts.CodeExistsAsync(request.Code.Trim(), cancellationToken))
        {
            return LedgerErrors.AccountCodeTaken(request.Code.Trim());
        }

        var created = Account.Create(request.Code, request.Name, request.Type);
        if (created.IsFailure)
        {
            return created.Error;
        }

        accounts.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToDto();
    }
}
