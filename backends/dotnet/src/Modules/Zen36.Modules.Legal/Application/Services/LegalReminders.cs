using Microsoft.Extensions.Options;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Legal.Application.Services;

/// <summary>Told to those who act on it: notice dates of contracts, obligations and the next step of cases. Same rules as the reminders screen.</summary>
public sealed class LegalReminders(ILegalRepository store, IOptionsMonitor<LegalOptions> options) : IReminderSource
{
    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var horizon = today.AddDays(options.CurrentValue.ReminderDays);
        return
        [
            .. (await store.ListContractsAsync(cancellationToken)).Where(c => c.NeedsNotice(today) && c.NoticeDate <= horizon)
                .Select(c => new Reminder("legal.contract", $"{c.Id}", c.Number, c.Title, c.NoticeDate!.Value, $"/legal/contracts/{c.Id}", "legal.contracts.manage")),
            .. (await store.ListObligationsAsync(cancellationToken)).Where(o => o.NextDueDate <= horizon)
                .Select(o => new Reminder("legal.obligation", $"{o.Id}", o.Number, o.Title, o.NextDueDate!.Value, $"/legal/obligations/{o.Id}", "legal.obligations.manage")),
            .. (await store.ListCasesAsync(true, cancellationToken)).Where(c => c.NextAction?.NextActionOn <= horizon)
                .Select(c => new Reminder("legal.case", $"{c.Id}", c.Number, c.Title, c.NextAction!.NextActionOn!.Value, $"/legal/cases/{c.Id}", "legal.cases.manage")),
        ];
    }
}
