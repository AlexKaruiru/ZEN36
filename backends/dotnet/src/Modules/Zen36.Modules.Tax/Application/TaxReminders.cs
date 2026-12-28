using Zen36.Modules.Tax.Domain;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Tax.Application;

/// <summary>Returns not filed yet, from a week before they are due until a month after.</summary>
public sealed class TaxReminders(ITaxRepository store) : IReminderSource
{
    private const int DaysBefore = 7;
    private const int DaysAfter = 31;

    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var obligations = await store.ListAsync<TaxObligation>(o => o.IsActive, cancellationToken);
        var months = Enumerable.Range(1, 3).Select(back => new DateOnly(today.Year, today.Month, 1).AddMonths(-back)).ToList();
        var from = months[^1].Year;
        var filed = (await store.ListAsync<TaxReturn>(r => r.Year >= from && r.Status != ReturnStatus.Draft, cancellationToken))
            .Select(r => (r.ObligationCode, r.Year, r.Month)).ToHashSet();
        return
        [
            .. from o in obligations
               from m in months
               let due = o.DueDate(m.Year, m.Month)
               where o.Covers(m.Year, m.Month) && !filed.Contains((o.Code, m.Year, m.Month)) && due <= today.AddDays(DaysBefore) && due >= today.AddDays(-DaysAfter)
               select new Reminder("tax.return", $"{o.Code}:{m:yyyy-MM}", $"{m:yyyy-MM}", o.Name, due, "/tax/calendar", "tax.returns.file"),
        ];
    }
}
