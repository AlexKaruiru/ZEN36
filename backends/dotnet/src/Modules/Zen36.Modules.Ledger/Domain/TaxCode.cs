using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>Net, tax and gross for one amount, rounded to cents (half away from zero).</summary>
public sealed record TaxBreakdown(decimal Net, decimal Tax, decimal Gross);

/// <summary>
/// A tax code such as VAT16 (16 %), VAT0 (zero-rated) or EXEMPT. The rate never changes once created:
/// posted documents keep pointing at the code they used, so a new rate means a new code and the old one
/// deactivated. Output account = tax collected on sales; input account = tax claimable on purchases.
/// Maker-checker when the installation's approval policy requires it for "fin.tax_code"; only Approved codes calculate.
/// </summary>
public sealed class TaxCode : ApprovableEntity
{
    public const string RecordType = "fin.tax_code";

    public const int CodeMaxLength = 20;

    public const decimal MaxRate = 100m;

    private TaxCode() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Percent, e.g. 16 for 16 %. Up to 4 decimals.</summary>
    public decimal Rate { get; private set; }

    public string? OutputAccountCode { get; private set; }

    public string? InputAccountCode { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<TaxCode> Create(string code, string name, decimal rate, string? outputAccountCode, string? inputAccountCode)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length == 0 || normalized.Length > CodeMaxLength)
        {
            return LedgerErrors.TaxCodeInvalid;
        }

        if (rate < 0 || rate > MaxRate || decimal.Round(rate, 4) != rate)
        {
            return LedgerErrors.TaxRateInvalid;
        }

        var output = Clean(outputAccountCode);
        var input = Clean(inputAccountCode);
        if (rate > 0 && (output is null || input is null))
        {
            return LedgerErrors.TaxAccountsRequired;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.TaxNameRequired;
        }

        return new TaxCode { Code = normalized, Name = name.Trim(), Rate = rate, OutputAccountCode = output, InputAccountCode = input, IsActive = true };
    }

    /// <summary>The only edit allowed; it needs approval again (when the policy requires approval).</summary>
    public Result Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.TaxNameRequired;
        }

        Name = name.Trim();
        MarkEdited();
        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
        {
            return LedgerErrors.TaxCodeAlreadyInState(Code, active: false);
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return LedgerErrors.TaxCodeAlreadyInState(Code, active: true);
        }

        IsActive = true;
        return Result.Success();
    }

    /// <summary>
    /// Splits an amount. Exclusive: the amount is net, tax is added. Inclusive: the amount is gross, tax is
    /// taken out. Net + tax always equals gross exactly, so a rule posting all three balances.
    /// <paramref name="decimals"/> = the document currency's minor units (2 for KES, 0 for JPY).
    /// </summary>
    public Result<TaxBreakdown> Calculate(decimal amount, bool inclusive, int decimals = 2, bool evenIfInactive = false)
    {
        if (Status != ApprovalStatus.Approved)
        {
            return LedgerErrors.TaxCodeNotApproved(Code, Status);
        }

        if (!IsActive && !evenIfInactive)
        {
            return LedgerErrors.TaxCodeInactive(Code);
        }

        if (amount < 0 || decimal.Round(amount, decimals) != amount)
        {
            return LedgerErrors.TaxAmountInvalid;
        }

        if (inclusive)
        {
            var tax = Round(amount * Rate / (MaxRate + Rate), decimals);
            return new TaxBreakdown(amount - tax, tax, amount);
        }

        var added = Round(amount * Rate / MaxRate, decimals);
        return new TaxBreakdown(amount, added, amount + added);
    }

    private static decimal Round(decimal value, int decimals) => decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private static string? Clean(string? accountCode) => string.IsNullOrWhiteSpace(accountCode) ? null : accountCode.Trim();
}
