using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Notifications;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Identity.Application.Services;

/// <summary>
/// The background work: tells people what waits for them, what became of what they entered and which dates are near, and mails
/// it to those who chose so. Every step may run again, or in two copies of the API at once: a key is told once per person.
/// </summary>
// Not yet: SMS (needs a provider), Branches (someone limited to one branch hears of every record they have the permission for).
public sealed partial class NotificationDispatcher(
    INotificationStore store,
    IIdentityRepository identity,
    IIdentityUnitOfWork unitOfWork,
    PermissionResolver permissions,
    IApprovalChanges changes,
    IEnumerable<IReminderSource> reminders,
    IEnumerable<INoticeSource> happenings,
    IMailStore mailStore,
    IOptionsMonitor<MailOptions> mail,
    IOptionsMonitor<NotificationOptions> options,
    IClock clock,
    ILogger<NotificationDispatcher> logger)
{
    /// <summary>Read again each time: a change is seen when its transaction ends, which can be a while after its time stamp.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromMinutes(5);

    private const int MaxLinesInMail = 40;

    private sealed record Person(string UserName, HashSet<string> Permissions, Dictionary<NotificationCategory, NotificationDelivery> Wants)
    {
        public NotificationDelivery Wish(NotificationCategory category) => Wants.GetValueOrDefault(category, NotificationDelivery.App);
    }

    public async Task TellChangesAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var cursor = await store.CursorAsync(cancellationToken);
        if (cursor is null)
        {
            // The first time: from now on, not everything that ever happened.
            store.Add(new NotificationCursor { ReadUpTo = now });
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
            return;
        }

        var since = cursor.ReadUpTo - Overlap;
        var changed = await changes.SinceAsync(since, cancellationToken);
        var news = await NewsAsync(since, cancellationToken);
        cursor.ReadUpTo = now;
        var people = changed.Count + news.Count > 0 ? await PeopleAsync(cancellationToken) : [];
        await AddNewAsync(
            from n in news
            from p in people
            where p.UserName == n.User && p.Permissions.Contains(n.Permission)
            select new Notification(p.UserName, n.Key, NotificationCategory.Tickets, n.Kind, null, n.Number, n.Path, now)
            {
                Name = n.Name, Actor = n.Actor, Remarks = n.Remarks, ByMail = p.Wish(NotificationCategory.Tickets) == NotificationDelivery.AppAndMail,
            },
            people, cancellationToken);
        if (changed.Count > 0)
        {
            var stillWaiting = changed.Where(c => c.Record is { } r && c.Notice.IsWaiting(r)).ToDictionary(c => c.RecordKey, WaitingKey);
            foreach (var open in await store.OpenWaitingAsync([.. changed.Select(c => c.RecordKey)], cancellationToken))
            {
                if (stillWaiting.GetValueOrDefault(open.RecordKey!) != open.Key)
                {
                    open.Close(now);
                }
            }

            await AddNewAsync(changed.Where(c => c.Record is not null).SelectMany(c => About(c, people, now)), cancellationToken);
        }

        await unitOfWork.TrySaveChangesAsync(cancellationToken); // false: another copy of the API told it
    }

    private async Task<List<Notice>> NewsAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var news = new List<Notice>();
        foreach (var source in happenings)
        {
            try
            {
                news.AddRange(await source.SinceAsync(since, cancellationToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogSource(source.GetType().Name, e.GetBaseException().Message); // within the overlap it is read again
            }
        }

        return news;
    }

    public async Task TellRemindersAsync(CancellationToken cancellationToken)
    {
        var (now, today) = (clock.UtcNow, clock.Today);
        var due = new List<Reminder>();
        foreach (var source in reminders)
        {
            try
            {
                due.AddRange(await source.DueAsync(today, cancellationToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                LogSource(source.GetType().Name, e.GetBaseException().Message); // the others still count
            }
        }

        if (due.Count > 0)
        {
            var people = await PeopleAsync(cancellationToken);
            await AddNewAsync(
                from r in due
                from p in people
                where p.Permissions.Contains(r.Permission) && (r.User is null || string.Equals(r.User, p.UserName, StringComparison.OrdinalIgnoreCase))
                let stage = r.Due > today ? "near" : r.Due == today ? "today" : "late"
                select new Notification(p.UserName, $"{r.Kind}:{r.Id}:{r.Due:yyyyMMdd}:{stage}", NotificationCategory.Reminders, r.Kind, null, r.Number, r.Path, now)
                {
                    Name = r.Name, Due = r.Due, ByMail = p.Wish(NotificationCategory.Reminders) == NotificationDelivery.AppAndMail,
                },
                people, cancellationToken);
            await unitOfWork.TrySaveChangesAsync(cancellationToken);
        }

        await store.DeleteBeforeAsync(now.AddDays(-Math.Max(options.CurrentValue.KeepDays, 1)), cancellationToken);
    }

    /// <summary>One mail per person with all that is new, at most every so many minutes.</summary>
    public async Task MailAsync(CancellationToken cancellationToken)
    {
        if (!mail.CurrentValue.IsReady)
        {
            return;
        }

        var now = clock.UtcNow;
        var waiting = await store.ToMailAsync(now.AddMinutes(-options.CurrentValue.MailEveryMinutes), cancellationToken);
        foreach (var mine in waiting.GroupBy(n => n.UserName))
        {
            var list = mine.OrderBy(n => n.CreatedAt).ToList();
            list.ForEach(n => n.Mailed(now));
            if (await identity.FindUserAsync(mine.Key, cancellationToken) is { CanSignIn: true } user)
            {
                var message = MailMessage.CreateNotice(user.Email, Subject(list), Body(user.DisplayName, list), now);
                if (message.IsSuccess)
                {
                    mailStore.Add(message.Value);
                }
                else
                {
                    LogAddress(user.UserName, message.Error.Message);
                }
            }
        }

        if (waiting.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private static string WaitingKey(ApprovalChange c) => $"{c.RecordKey}:waiting:{c.Record!.ChangedAt.UtcTicks / 10}"; // a correction is news

    private static IEnumerable<(Person Person, Notification Notice)> About(ApprovalChange c, IReadOnlyList<Person> people, DateTimeOffset now)
    {
        var (record, rule) = (c.Record!, c.Notice);
        var maker = record.Maker ?? record.CreatedBy;
        bool Is(Person p, string? name) => string.Equals(p.UserName, name, StringComparison.OrdinalIgnoreCase);
        Notification New(Person p, string key, NotificationCategory category, string kind, string? actor, string? remarks) =>
            new(p.UserName, key, category, kind, rule.RecordTypeOf(record), rule.NumberOf(record), rule.PathOf(record), now)
            {
                RecordKey = c.RecordKey, Actor = actor, Remarks = remarks, ByMail = p.Wish(category) == NotificationDelivery.AppAndMail,
            };

        if (rule.IsWaiting(record))
        {
            // Those who may approve it: neither the maker nor whoever changed it last.
            return people.Where(p => p.Permissions.Contains(rule.Permission) && !Is(p, maker) && !Is(p, record.LastChangedBy))
                .Select(p => (p, New(p, WaitingKey(c), NotificationCategory.Approvals, Notification.Waiting, maker, null)));
        }

        var kind = record.Status switch
        {
            ApprovalStatus.Approved => Notification.Approved,
            ApprovalStatus.Rejected => Notification.Rejected,
            ApprovalStatus.Returned => Notification.Returned,
            _ => null,
        };
        // Approved by the maker: the kind needs no approval.
        return kind is null || record.VerifiedAt is not { } at || string.Equals(record.VerifiedBy, maker, StringComparison.OrdinalIgnoreCase)
            ? []
            : people.Where(p => Is(p, maker)).Select(p => (p, New(p, $"{c.RecordKey}:{kind}:{at.UtcTicks / 10}", NotificationCategory.Decisions, kind, record.VerifiedBy, record.VerifierRemarks)));
    }

    private Task AddNewAsync(IEnumerable<Notification> notices, IReadOnlyList<Person> people, CancellationToken cancellationToken)
    {
        var byName = people.ToDictionary(p => p.UserName);
        return AddNewAsync(notices.Select(n => (byName[n.UserName], n)), cancellationToken);
    }

    private async Task AddNewAsync(IEnumerable<(Person Person, Notification Notice)> notices, CancellationToken cancellationToken)
    {
        var wanted = notices.Where(x => x.Person.Wish(x.Notice.Category) != NotificationDelivery.Off).Select(x => x.Notice).ToList();
        if (wanted.Count == 0)
        {
            return;
        }

        var told = await store.ToldAsync([.. wanted.Select(n => n.Key).Distinct()], cancellationToken);
        foreach (var n in wanted.Where(n => told.Add((n.UserName, n.Key))))
        {
            store.Add(n);
        }
    }

    private async Task<IReadOnlyList<Person>> PeopleAsync(CancellationToken cancellationToken)
    {
        var wishes = (await store.PreferencesAsync(null, cancellationToken)).ToLookup(p => p.UserName);
        var people = new List<Person>();
        foreach (var user in (await identity.ListUsersAsync(cancellationToken)).Where(u => u.CanSignIn))
        {
            people.Add(new(user.UserName, [.. await permissions.ForUserAsync(user, cancellationToken)], wishes[user.UserName].ToDictionary(w => w.Category, w => w.Delivery)));
        }

        return people;
    }

    private static string Subject(List<Notification> list) =>
        list.Count == 1 ? OneLine(NotificationText.Of(list[0])) : string.Create(CultureInfo.InvariantCulture, $"ZEN36: {list.Count} notifications");

    private static string OneLine(string text)
    {
        var line = new string([.. text.Select(c => char.IsControl(c) ? ' ' : c)]);
        return line.Length > MailMessage.MaxSubject ? line[..MailMessage.MaxSubject] : line;
    }

    private string Body(string name, List<Notification> list)
    {
        var site = options.CurrentValue.AppUrl.TrimEnd('/');
        var end = "\n\nYou choose which notifications you get by e-mail under Notifications in ZEN36." + (site.Length > 0 ? $"\n{site}/notifications" : string.Empty);
        var body = $"Hello {name},\n";
        var shown = 0;
        foreach (var n in list.Take(MaxLinesInMail))
        {
            var item = $"\n- {OneLine(NotificationText.Of(n))}" + (site.Length > 0 ? $"\n  {site}{n.Path}" : string.Empty);
            if (body.Length + item.Length + end.Length + 50 > MailMessage.MaxBody)
            {
                break;
            }

            body += item;
            shown++;
        }

        return body + (shown < list.Count ? string.Create(CultureInfo.InvariantCulture, $"\n- and {list.Count - shown} more") : string.Empty) + end;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "What {Source} has to tell could not be read. {Reason}")]
    private partial void LogSource(string source, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No notification mail for {User}: {Reason}")]
    private partial void LogAddress(string user, string reason);
}

/// <summary>The English of the e-mails; on the screen the frontend has its own words for the same.</summary>
public static class NotificationText
{
    public static readonly IReadOnlyDictionary<string, string> Records = new Dictionary<string, string>
    {
        ["core.user"] = "User", ["core.role"] = "Role", ["core.setting"] = "Setting", ["core.app"] = "Connected app",
        ["fin.ar_invoice"] = "Invoice", ["fin.ar_receipt"] = "Receipt", ["fin.ap_bill"] = "Supplier bill", ["fin.ap_payment"] = "Payment", ["fin.bank_entry"] = "Bank entry",
        ["fin.ar_credit_note"] = "Credit note", ["fin.ap_debit_note"] = "Debit note", ["fin.ar_refund"] = "Refund to customer", ["fin.ap_refund"] = "Refund from supplier",
        ["fin.budget"] = "Budget", ["fin.exchange_rate"] = "Exchange rate", ["fin.tax_code"] = "Tax code", ["fin.posting_rule"] = "Posting rule",
        ["fa.asset"] = "Asset", ["fa.depreciation_run"] = "Depreciation run", ["fa.adjustment"] = "Asset change", ["fa.disposal"] = "Asset disposal",
        ["inv.receipt"] = "Stock receipt", ["inv.issue"] = "Stock issue", ["inv.transfer"] = "Stock transfer", ["inv.arrival"] = "Arrival", ["inv.count"] = "Stock count",
        ["proc.purchase_order"] = "Purchase order", ["proc.goods_receipt"] = "Goods receipt", ["proc.return"] = "Return to supplier", ["proc.landed_cost"] = "Landed cost", ["inv.offer"] = "Offer", ["hr.leave_request"] = "Leave", ["sales.quote"] = "Quote", ["sales.sales_order"] = "Sales order", ["sales.delivery"] = "Delivery", ["sales.return"] = "Return from customer",
        ["hr.payroll_run"] = "Payroll run", ["legal.contract"] = "Contract",
    };

    public static readonly IReadOnlyDictionary<string, string> Reminders = new Dictionary<string, string>
    {
        ["legal.contract"] = "Contract notice", ["legal.obligation"] = "Obligation", ["legal.case"] = "Next step of case", ["tax.return"] = "Tax return",
        ["crm.activity"] = "Activity", ["crm.ticket"] = "Customer ticket", ["sales.quote"] = "Quote ends", ["proc.shipment"] = "Free days end for shipment", ["prj.milestone"] = "Milestone of",
    };

    public static readonly IReadOnlyDictionary<string, string> Tickets = new Dictionary<string, string>
    {
        ["ticket.assigned"] = "is yours now", ["ticket.unassigned"] = "is new and nobody has it", ["ticket.comment"] = "has a new comment", ["ticket.answer_late"] = "waits too long for an answer",
        ["ticket.escalated"] = "is late", ["ticket.resolved"] = "is solved", ["ticket.reopened"] = "is open again",
    };

    public static string Of(Notification n)
    {
        var record = $"{Records.GetValueOrDefault(n.RecordType ?? string.Empty, "Record")} {n.Number}";
        if (Tickets.TryGetValue(n.Kind, out var what))
        {
            return $"Ticket {n.Number} {what}: {n.Name}";
        }

        var why = string.IsNullOrWhiteSpace(n.Remarks) ? string.Empty : $": {n.Remarks}";
        return n.Kind switch
        {
            Notification.Waiting => $"{record} from {n.Actor} waits for your approval",
            Notification.Approved => $"{record} is approved by {n.Actor}{why}",
            Notification.Rejected => $"{record} is rejected by {n.Actor}{why}",
            Notification.Returned => $"{record} is sent back by {n.Actor}{why}",
            _ => $"{string.Join(' ', new[] { Reminders.GetValueOrDefault(n.Kind, "Reminder"), n.Number, n.Name }.Where(x => !string.IsNullOrEmpty(x)))}, due {n.Due?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}",
        };
    }
}
