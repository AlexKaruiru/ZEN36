using Zen36.SharedKernel;

namespace Zen36.Modules.Hr;

public sealed class HrOptions
{
    public const string SectionName = "Hr";

    private TimeSpan? _offset;

    /// <summary>Decimals pay amounts are rounded to (per item).</summary>
    public int AmountDecimals { get; set; } = 2;

    /// <summary>Expense account debited with basic salaries.</summary>
    public string SalariesExpenseAccountCode { get; set; } = string.Empty;

    /// <summary>Liability account credited with net pay until it is paid out (through cash and bank).</summary>
    public string NetPayAccountCode { get; set; } = string.Empty;

    /// <summary>
    /// Settings file only: how far the clock on the wall is ahead of UTC. A fixed offset, as the host runs without ICU data.
    /// Not yet: countries with summer time, clients in more than one time zone.
    /// </summary>
    public TimeSpan UtcOffset { get => _offset ?? BusinessTime.Local(DateTimeOffset.UtcNow).Offset; set => _offset = value; }

    /// <summary>In so many minutes after the start of the day is not late yet.</summary>
    public int LateAfterMinutes { get; set; } = 10;

    /// <summary>Who starts or leaves during a month is paid the working days they were employed.</summary>
    public bool PayOnlyDaysEmployed { get; set; } = true;

    /// <summary>Leave of an unpaid kind lowers the pay of its month.</summary>
    public bool DeductUnpaidLeave { get; set; } = true;

    /// <summary>So do working days without clocking in, leave or an excuse. Only for clients where everybody clocks in.</summary>
    public bool DeductAbsence { get; set; }

    /// <summary>What a new notice starts with: pay waits for clearance. HR decides per person.</summary>
    public bool HoldPayOnNotice { get; set; }

    /// <summary>Income account for what is taken from final pay because it was not given back.</summary>
    public string NotReturnedAccountCode { get; set; } = string.Empty;

    /// <summary>What was not given back is only taken until all deductions reach two thirds of the pay (Kenya, Employment Act 2007 s. 19(3)).</summary>
    public bool LimitDeductions { get; set; } = true;

    /// <summary>From the day after the last day of work their user cannot sign in.</summary>
    public bool CloseSignInAfterLeaving { get; set; } = true;

    /// <summary>So many days before a contract or a probation ends, HR is told.</summary>
    public int RemindDays { get; set; } = 30;

    /// <summary>The longest probation: six months, and six more if agreed (Kenya, Employment Act 2007 s. 42(2)).</summary>
    public int MostProbationMonths { get; set; } = 12;

    /// <summary>Settings file only: folder for contract templates and signed copies (outside the web root; back it up with the database). Uploads are refused while empty.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public ClockWithOptions ClockWith { get; set; } = new();
}

/// <summary>The ways of clocking in and out this client uses.</summary>
public sealed class ClockWithOptions
{
    public bool Scan { get; set; } = true;

    public bool AtPlace { get; set; } = true;

    public bool Remote { get; set; } = true;

    public bool App { get; set; }

    public bool Pin { get; set; }

    public bool Biometric { get; set; }

    public bool Card { get; set; }

    public bool Ussd { get; set; }

    internal IReadOnlyList<Domain.ClockMethod> Enabled =>
    [
        .. new[]
        {
            (Domain.ClockMethod.Scan, Scan), (Domain.ClockMethod.AtPlace, AtPlace), (Domain.ClockMethod.Remote, Remote), (Domain.ClockMethod.App, App),
            (Domain.ClockMethod.Pin, Pin), (Domain.ClockMethod.Biometric, Biometric), (Domain.ClockMethod.Card, Card), (Domain.ClockMethod.Ussd, Ussd),
        }.Where(m => m.Item2).Select(m => m.Item1),
    ];
}
