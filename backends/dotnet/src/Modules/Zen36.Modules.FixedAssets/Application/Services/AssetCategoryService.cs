using FluentValidation;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Application.Validators;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Application.Services;

public sealed class AssetCategoryService(
    IAssetCategoryRepository categories,
    IChartOfAccounts chart,
    IAccountList accountList,
    IFaUnitOfWork unitOfWork,
    IValidator<CreateAssetCategoryRequest> validator) : IAssetCategoryService
{
    public async Task<IReadOnlyList<AssetAccountDto>> ListAccountsAsync(CancellationToken cancellationToken) =>
        (await accountList.ListActiveAsync(cancellationToken)).Select(a => new AssetAccountDto(a.Code, a.Name, a.Type)).ToList();

    public async Task<IReadOnlyList<AssetCategoryDto>> ListAsync(CancellationToken cancellationToken) =>
        (await categories.ListAsync(cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<AssetCategoryDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await categories.GetAsync(Normalize(code), false, cancellationToken) is { } c ? c.ToDto() : FaErrors.CategoryNotFound(code);

    public async Task<Result<AssetCategoryDto>> CreateAsync(CreateAssetCategoryRequest r, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(r, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = AssetCategory.Create(
            r.Code, r.Name, r.Method, r.UsefulLifeMonths, r.AnnualRatePercent,
            r.AssetAccountCode, r.AccumulatedDepreciationAccountCode, r.DepreciationExpenseAccountCode, r.DisposalAccountCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var category = created.Value;
        if (await categories.CodeExistsAsync(category.Code, cancellationToken))
        {
            return FaErrors.CategoryCodeTaken(category.Code);
        }

        var accounts = await CheckAccountsAsync(category, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        categories.Add(category);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? category.ToDto() : FaErrors.CategoryCodeTaken(category.Code);
    }

    public async Task<Result<AssetCategoryDto>> UpdateAsync(string code, UpdateAssetCategoryRequest r, CancellationToken cancellationToken)
    {
        var category = await categories.GetAsync(Normalize(code), true, cancellationToken);
        if (category is null)
        {
            return FaErrors.CategoryNotFound(code);
        }

        var updated = category.Update(
            r.Name, r.Method, r.UsefulLifeMonths, r.AnnualRatePercent,
            r.AssetAccountCode, r.AccumulatedDepreciationAccountCode, r.DepreciationExpenseAccountCode, r.DisposalAccountCode);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        var accounts = await CheckAccountsAsync(category, cancellationToken);
        if (accounts.IsFailure)
        {
            return accounts.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return category.ToDto();
    }

    public async Task<Result<AssetCategoryDto>> SetActiveAsync(string code, bool active, CancellationToken cancellationToken)
    {
        var category = await categories.GetAsync(Normalize(code), true, cancellationToken);
        if (category is null)
        {
            return FaErrors.CategoryNotFound(code);
        }

        var changed = active ? category.Activate() : category.Deactivate();
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return category.ToDto();
    }

    private Task<Result> CheckAccountsAsync(AssetCategory c, CancellationToken cancellationToken) =>
        chart.CheckAsync(
        [
            (c.AssetAccountCode, AccountChecks.Asset),
            (c.AccumulatedDepreciationAccountCode, AccountChecks.Asset),
            (c.DepreciationExpenseAccountCode, AccountChecks.Expense),
            (c.DisposalAccountCode, AccountChecks.IncomeOrExpense),
        ], cancellationToken);

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
