using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

public enum FiscalPeriodStatus
{
    Open,
    Closed,
}

/// <summary>
/// An accounting period (usually a month). Journals dated in a Closed period are refused, so closed books stay
/// closed. Dates with no period are allowed for now (see STATE.md open questions). Audited: who closed or
/// reopened it is stamped and logged by the interceptor.
/// </summary>
public sealed class FiscalPeriod : AuditableEntity
{
    private FiscalPeriod() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    /// <summary>First day, inclusive.</summary>
    public DateOnly StartDate { get; private set; }

    /// <summary>Last day, inclusive.</summary>
    public DateOnly EndDate { get; private set; }

    public FiscalPeriodStatus Status { get; private set; }

    public static Result<FiscalPeriod> Create(string code, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return LedgerErrors.PeriodCodeRequired;
        }

        if (endDate < startDate)
        {
            return LedgerErrors.PeriodDatesInvalid;
        }

        return new FiscalPeriod { Code = code.Trim(), StartDate = startDate, EndDate = endDate, Status = FiscalPeriodStatus.Open };
    }

    public bool Contains(DateOnly date) => date >= StartDate && date <= EndDate;

    public Result Close()
    {
        if (Status == FiscalPeriodStatus.Closed)
        {
            return LedgerErrors.PeriodAlreadyClosed(Code);
        }

        Status = FiscalPeriodStatus.Closed;
        return Result.Success();
    }

    public Result Reopen()
    {
        if (Status == FiscalPeriodStatus.Open)
        {
            return LedgerErrors.PeriodAlreadyOpen(Code);
        }

        Status = FiscalPeriodStatus.Open;
        return Result.Success();
    }

    /// <summary>The posting rule: may a journal be dated <paramref name="date"/> given this period (or none)?</summary>
    public static Result EnsureCanPost(FiscalPeriod? period, DateOnly date) =>
        period is { Status: FiscalPeriodStatus.Closed } && period.Contains(date)
            ? LedgerErrors.PeriodClosed(period.Code, date)
            : Result.Success();
}
