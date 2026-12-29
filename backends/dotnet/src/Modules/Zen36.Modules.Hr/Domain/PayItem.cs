using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

public enum PayItemKind
{
    /// <summary>Paid to the employee on top of basic (allowance, overtime). Dr expense.</summary>
    Earning,

    /// <summary>Taken from the employee's pay (income tax, pension, loan). Cr liability.</summary>
    Deduction,

    /// <summary>Paid by the employer on top of pay (employer pension, levy). Dr expense, Cr liability.</summary>
    EmployerCost,
}

public enum PayMethod
{
    /// <summary>An amount set per employee.</summary>
    Fixed,

    /// <summary>Rate % of the basis, optionally capped.</summary>
    Percent,

    /// <summary>Progressive bands on the basis (income tax), less a relief, never below 0, optionally capped.</summary>
    Bands,

    /// <summary>The same amount for everybody who is paid, from the rate in force (a training levy per head).</summary>
    Flat,
}

/// <summary>What an item is for the authorities: the monthly returns are put together by it, whatever the item is called.</summary>
public enum PayrollTax
{
    /// <summary>Income tax (PAYE).</summary>
    IncomeTax,

    /// <summary>State pension (NSSF).</summary>
    Pension,

    /// <summary>State health insurance (SHIF).</summary>
    Health,

    /// <summary>Affordable housing levy.</summary>
    HousingLevy,

    /// <summary>Industrial training levy (NITA).</summary>
    TrainingLevy,
}

public enum PayBasis
{
    Basic,

    /// <summary>Basic plus all earnings.</summary>
    Gross,

    /// <summary>Basic plus taxable earnings, less deductions that reduce taxable pay.</summary>
    Taxable,
}

/// <summary>
/// A pay item definition. Statutory rules (tax bands, pension and health rates, caps, reliefs) are rate versions with
/// effective dates, never code, so one build serves several countries and a rate change is just a new version.
/// </summary>
public sealed partial class PayItem : AuditableEntity
{
    private readonly List<PayItemRate> _rates = [];

    private PayItem() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PayItemKind Kind { get; private set; }

    public PayMethod Method { get; private set; }

    public PayBasis Basis { get; private set; }

    /// <summary>Earnings: counts toward taxable pay.</summary>
    public bool Taxable { get; private set; }

    /// <summary>Deductions: taken before tax (e.g. pension), so it lowers taxable pay.</summary>
    public bool ReducesTaxable { get; private set; }

    /// <summary>Statutory items apply to every employee without assigning them.</summary>
    public bool AppliesToAll { get; private set; }

    /// <summary>Fixed earnings: less for days not paid, as the basic salary (a house allowance; not a one-off bonus).</summary>
    public bool ByDaysPaid { get; private set; }

    /// <summary>Order within the same basis step (lower first).</summary>
    public int Sequence { get; private set; }

    public string? ExpenseAccountCode { get; private set; }

    public string? LiabilityAccountCode { get; private set; }

    /// <summary>Goes on the return of this tax; null for everything else.</summary>
    public PayrollTax? Tax { get; private set; }

    public bool IsActive { get; private set; } = true;

    public IReadOnlyList<PayItemRate> Rates => _rates;

    public static Result<PayItem> Create(
        string code, string name, PayItemKind kind, PayMethod method, PayBasis basis, bool taxable, bool reducesTaxable, bool appliesToAll, int sequence,
        string? expenseAccount, string? liabilityAccount, bool byDaysPaid = false, PayrollTax? tax = null)
    {
        var cleanCode = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!CodePattern().IsMatch(cleanCode) || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return HrErrors.CodeInvalid;
        }

        var expense = string.IsNullOrWhiteSpace(expenseAccount) ? null : expenseAccount.Trim();
        var liability = string.IsNullOrWhiteSpace(liabilityAccount) ? null : liabilityAccount.Trim();
        var valid = kind switch
        {
            PayItemKind.Earning => method is PayMethod.Fixed or PayMethod.Percent && basis == PayBasis.Basic && !reducesTaxable && expense is not null && liability is null,
            PayItemKind.Deduction => !taxable && expense is null && liability is not null,
            _ => !taxable && !reducesTaxable && expense is not null && liability is not null,
        };
        if (!valid || (reducesTaxable && basis == PayBasis.Taxable) || (appliesToAll && method == PayMethod.Fixed) || expense?.Length > 20 || liability?.Length > 20)
        {
            return HrErrors.PayItemSetupInvalid;
        }

        if (byDaysPaid && (kind != PayItemKind.Earning || method != PayMethod.Fixed))
        {
            return HrErrors.ByDaysPaidInvalid;
        }

        if (!TaxFits(tax, kind, method))
        {
            return HrErrors.PayrollTaxInvalid;
        }

        return new PayItem
        {
            Code = cleanCode, Name = name.Trim(), Kind = kind, Method = method, Basis = basis, Taxable = taxable, ReducesTaxable = reducesTaxable,
            AppliesToAll = appliesToAll, Sequence = sequence, ExpenseAccountCode = expense, LiabilityAccountCode = liability, ByDaysPaid = byDaysPaid, Tax = tax,
        };
    }

    /// <summary>Income tax and health are the employee's alone, the training levy the employer's; income tax goes by bands.</summary>
    private static bool TaxFits(PayrollTax? tax, PayItemKind kind, PayMethod method) => tax switch
    {
        null => true,
        PayrollTax.IncomeTax => kind == PayItemKind.Deduction && method == PayMethod.Bands,
        PayrollTax.Health => kind == PayItemKind.Deduction,
        PayrollTax.TrainingLevy => kind == PayItemKind.EmployerCost,
        _ => kind != PayItemKind.Earning,
    };

    /// <summary>Name, order and accounts, from the next run on. How it is worked out never changes: that needs a new item.</summary>
    public Result Update(string name, int sequence, string? expenseAccount, string? liabilityAccount, bool byDaysPaid = false, PayrollTax? tax = null)
    {
        if (!TaxFits(tax, Kind, Method))
        {
            return HrErrors.PayrollTaxInvalid;
        }

        if (byDaysPaid && (Kind != PayItemKind.Earning || Method != PayMethod.Fixed))
        {
            return HrErrors.ByDaysPaidInvalid;
        }

        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
        {
            return HrErrors.CodeInvalid;
        }

        var expense = string.IsNullOrWhiteSpace(expenseAccount) ? null : expenseAccount.Trim();
        var liability = string.IsNullOrWhiteSpace(liabilityAccount) ? null : liabilityAccount.Trim();
        if (expense is null != ExpenseAccountCode is null || liability is null != LiabilityAccountCode is null || expense?.Length > 20 || liability?.Length > 20)
        {
            return HrErrors.PayItemSetupInvalid;
        }

        Name = name.Trim();
        Sequence = sequence;
        ByDaysPaid = byDaysPaid;
        Tax = tax;
        ExpenseAccountCode = expense;
        LiabilityAccountCode = liability;
        return Result.Success();
    }

    /// <summary>Adds a rate version. Fixed items have no rates.</summary>
    public Result AddRate(DateOnly effectiveFrom, decimal? rate, decimal? cap, decimal? relief, IReadOnlyList<(decimal From, decimal Rate)> bands,
        decimal? minimum = null, decimal? amount = null)
    {
        if (_rates.Any(r => r.EffectiveFrom == effectiveFrom))
        {
            return HrErrors.RateExists(Code, effectiveFrom);
        }

        var ok = Method switch
        {
            PayMethod.Percent => rate is >= 0 and <= 100 && bands.Count == 0,
            PayMethod.Bands => rate is null && bands.Count > 0 && bands[0].From == 0
                && bands.Zip(bands.Skip(1)).All(p => p.Second.From > p.First.From) && bands.All(b => b.Rate is >= 0 and <= 100),
            PayMethod.Flat => amount is > 0 && rate is null && cap is null && bands.Count == 0,
            _ => false,
        };
        if (!ok || (amount is not null && Method != PayMethod.Flat) || (minimum is not null && Method != PayMethod.Percent) || minimum < 0 || minimum > cap || cap < 0 || relief < 0 || (relief is not null && Method != PayMethod.Bands))
        {
            return HrErrors.RateInvalid;
        }

        _rates.Add(new PayItemRate(Id, effectiveFrom, rate, cap, relief, bands, minimum, amount));
        return Result.Success();
    }

    /// <summary>The version in force on <paramref name="date"/>: the latest one starting on or before it.</summary>
    public PayItemRate? RateOn(DateOnly date) => _rates.Where(r => r.EffectiveFrom <= date).MaxBy(r => r.EffectiveFrom);

    public void SetActive(bool active) => IsActive = active;

    [GeneratedRegex("^[A-Z0-9_-]{1,20}$")]
    internal static partial Regex CodePattern();
}

public sealed class PayItemRate : Entity
{
    private readonly List<PayItemBand> _bands = [];

    private PayItemRate() { } // EF Core

    internal PayItemRate(Guid payItemId, DateOnly effectiveFrom, decimal? rate, decimal? cap, decimal? relief, IReadOnlyList<(decimal From, decimal Rate)> bands, decimal? minimum, decimal? amount)
    {
        PayItemId = payItemId;
        EffectiveFrom = effectiveFrom;
        Rate = rate;
        Cap = cap;
        Relief = relief;
        Minimum = minimum;
        Amount = amount;
        _bands.AddRange(bands.Select((b, i) => new PayItemBand(Id, i + 1, b.From, b.Rate)));
    }

    public Guid PayItemId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public decimal? Rate { get; private set; }

    /// <summary>Most the item can be in one period.</summary>
    public decimal? Cap { get; private set; }

    /// <summary>Bands only: subtracted from the banded amount (e.g. personal relief).</summary>
    public decimal? Relief { get; private set; }

    /// <summary>Percent only: the least it is for whoever is paid anything.</summary>
    public decimal? Minimum { get; private set; }

    /// <summary>Flat only.</summary>
    public decimal? Amount { get; private set; }

    /// <summary>What the bands come to on a basis, before the relief.</summary>
    public decimal OnBands(decimal basis)
    {
        var total = 0m;
        var bands = _bands.OrderBy(b => b.LineNo).ToList();
        for (var i = 0; i < bands.Count && basis > bands[i].FromAmount; i++)
        {
            var top = i + 1 < bands.Count ? Math.Min(basis, bands[i + 1].FromAmount) : basis;
            total += (top - bands[i].FromAmount) * bands[i].Rate / 100m;
        }

        return total;
    }

    public IReadOnlyList<PayItemBand> Bands => _bands;
}

/// <summary>Band <see cref="LineNo"/> taxes the part of the basis from <see cref="FromAmount"/> up to the next band's start.</summary>
public sealed class PayItemBand : Entity
{
    private PayItemBand() { } // EF Core

    internal PayItemBand(Guid rateId, int lineNo, decimal from, decimal rate)
    {
        RateId = rateId;
        LineNo = lineNo;
        FromAmount = from;
        Rate = rate;
    }

    public Guid RateId { get; private set; }

    public int LineNo { get; private set; }

    public decimal FromAmount { get; private set; }

    public decimal Rate { get; private set; }
}
