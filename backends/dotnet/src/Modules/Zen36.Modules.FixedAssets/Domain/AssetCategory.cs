using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Domain;

public enum DepreciationMethod
{
    /// <summary>(cost - residual) / useful life, every month; the last month takes the rounding rest.</summary>
    StraightLine,

    /// <summary>Net book value x annual rate / 12, every month, never below the residual value.</summary>
    ReducingBalance,
}

/// <summary>
/// Defaults for a class of assets (vehicles, computers...). An asset copies the method, terms and accounts when it is
/// created, so changing a category later never changes assets already registered.
/// </summary>
public sealed partial class AssetCategory : AuditableEntity
{
    public const int CodeMaxLength = 20;

    private AssetCategory() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DepreciationMethod Method { get; private set; }

    public int? UsefulLifeMonths { get; private set; }

    public decimal? AnnualRatePercent { get; private set; }

    /// <summary>Asset (cost) account, debited on acquisition.</summary>
    public string AssetAccountCode { get; private set; } = string.Empty;

    /// <summary>Asset (contra) account, credited by depreciation.</summary>
    public string AccumulatedDepreciationAccountCode { get; private set; } = string.Empty;

    /// <summary>Expense account, debited by depreciation.</summary>
    public string DepreciationExpenseAccountCode { get; private set; } = string.Empty;

    /// <summary>Income or Expense account for the gain or loss on disposal.</summary>
    public string DisposalAccountCode { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static Result<AssetCategory> Create(
        string code, string name, DepreciationMethod method, int? usefulLifeMonths, decimal? annualRatePercent,
        string assetAccount, string accumulatedAccount, string expenseAccount, string disposalAccount)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length > CodeMaxLength || !CodePattern().IsMatch(normalized))
        {
            return FaErrors.CategoryCodeInvalid;
        }

        var category = new AssetCategory { Code = normalized };
        var set = category.Update(name, method, usefulLifeMonths, annualRatePercent, assetAccount, accumulatedAccount, expenseAccount, disposalAccount);
        return set.IsFailure ? set.Error : category;
    }

    public Result Update(
        string name, DepreciationMethod method, int? usefulLifeMonths, decimal? annualRatePercent,
        string assetAccount, string accumulatedAccount, string expenseAccount, string disposalAccount)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return FaErrors.NameRequired;
        }

        var terms = CheckTerms(method, usefulLifeMonths, annualRatePercent);
        if (terms.IsFailure)
        {
            return terms;
        }

        string[] accounts = [assetAccount, accumulatedAccount, expenseAccount, disposalAccount];
        if (accounts.Any(a => string.IsNullOrWhiteSpace(a) || a.Trim().Length > 20))
        {
            return FaErrors.AccountsRequired;
        }

        Name = name.Trim();
        Method = method;
        UsefulLifeMonths = method == DepreciationMethod.StraightLine ? usefulLifeMonths : null;
        AnnualRatePercent = method == DepreciationMethod.ReducingBalance ? annualRatePercent : null;
        AssetAccountCode = assetAccount.Trim();
        AccumulatedDepreciationAccountCode = accumulatedAccount.Trim();
        DepreciationExpenseAccountCode = expenseAccount.Trim();
        DisposalAccountCode = disposalAccount.Trim();
        return Result.Success();
    }

    public Result Activate() => SetActive(true);

    public Result Deactivate() => SetActive(false);

    internal static Result CheckTerms(DepreciationMethod method, int? life, decimal? rate) => method switch
    {
        DepreciationMethod.StraightLine when life is >= 1 and <= 1200 => Result.Success(),
        DepreciationMethod.ReducingBalance when rate is > 0 and <= 100 && decimal.Round(rate.Value, 4) == rate => Result.Success(),
        _ => FaErrors.MethodTermsInvalid,
    };

    private Result SetActive(bool active)
    {
        if (IsActive == active)
        {
            return FaErrors.CategoryAlreadyInState(Code, active);
        }

        IsActive = active;
        return Result.Success();
    }

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9._-]*$")]
    private static partial Regex CodePattern();
}
