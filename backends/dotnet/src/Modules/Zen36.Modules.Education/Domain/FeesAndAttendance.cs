using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Education.Domain;

/// <summary>A student takes an optional fee line (by its description) in a term.</summary>
public sealed class FeeOptIn : AuditableEntity
{
    private FeeOptIn() { } // EF Core

    public FeeOptIn(Guid termId, Guid studentId, string item) => (TermId, StudentId, Item) = (termId, studentId, item.Trim().ToUpperInvariant());

    public Guid TermId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>The fee line's description in upper case.</summary>
    public string Item { get; private set; } = string.Empty;
}

/// <summary>
/// A bursary, scholarship or discount (sibling, staff child) for a student in a term: a percentage off every fee line, or a
/// fixed amount off the term's fees. Applied when fees are billed; an invoice already raised is not changed.
/// </summary>
public sealed class Bursary : AuditableEntity
{
    private Bursary() { } // EF Core

    public Guid TermId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public decimal? Percent { get; private set; }

    public decimal? Amount { get; private set; }

    public static Result<Bursary> Create(Guid termId, Guid studentId, string? name, decimal? percent, decimal? amount)
    {
        if (EduErrors.Text(name, 100, "Bursary name").IsFailure || (percent is null) == (amount is null)
            || percent is { } p && (p <= 0 || p > 100 || decimal.Round(p, 2) != p) || amount is { } a && (a <= 0 || decimal.Round(a, 2) != a))
        {
            return EduErrors.Invalid("Bursary: a name and either a percent (above 0, up to 100) or an amount above 0, 2 decimals.");
        }

        return new Bursary { TermId = termId, StudentId = studentId, Name = name!.Trim(), Percent = percent, Amount = amount };
    }
}

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4,
}

/// <summary>One student's mark in the class register for a day (one per student per day; retaking the register updates it).</summary>
public sealed class AttendanceMark : AuditableEntity
{
    private AttendanceMark() { } // EF Core

    public AttendanceMark(DateOnly date, Guid streamId, Guid studentId, AttendanceStatus status, string? note, string takenBy)
    {
        (Date, StudentId) = (date, studentId);
        Set(streamId, status, note, takenBy);
    }

    public DateOnly Date { get; private set; }

    public Guid StreamId { get; private set; }

    public Guid StudentId { get; private set; }

    public AttendanceStatus Status { get; private set; }

    public string? Note { get; private set; }

    public string TakenBy { get; private set; } = string.Empty;

    public void Set(Guid streamId, AttendanceStatus status, string? note, string takenBy) =>
        (StreamId, Status, Note, TakenBy) = (streamId, status, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), takenBy);
}

/// <summary>Takes bursaries off fee lines: each percentage off every line, then what is left of fixed amounts off lines in order.</summary>
public static class FeeCalculator
{
    public sealed record Line(string Description, string IncomeAccountCode, decimal Amount, decimal Charged);

    /// <param name="fixedLeft">Fixed-amount bursaries of the term not yet used by earlier invoices.</param>
    public static (IReadOnlyList<Line> Lines, decimal Discount, decimal FixedDiscount) Apply(
        IReadOnlyList<(string Description, string IncomeAccountCode, decimal Amount)> lines, decimal percent, decimal fixedLeft)
    {
        percent = Math.Min(percent, 100);
        var result = new List<Line>();
        decimal fixedUsed = 0, discount = 0;
        foreach (var l in lines)
        {
            var charged = l.Amount - decimal.Round(l.Amount * percent / 100, 2, MidpointRounding.AwayFromZero);
            var off = Math.Min(charged, Math.Max(0, fixedLeft - fixedUsed));
            charged -= off;
            fixedUsed += off;
            discount += l.Amount - charged;
            result.Add(new(l.Description, l.IncomeAccountCode, l.Amount, charged));
        }

        return (result, discount, fixedUsed);
    }
}
