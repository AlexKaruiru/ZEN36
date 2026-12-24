using Zen36.Modules.Banking.Domain;
using Zen36.Modules.Hr.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Banking.Application;

/// <summary>Audit reports: who had core banking access on a date, leavers still active, access requests, GL batches.</summary>
public sealed class BankingReportSource(IBankingRepository store, IStaffDirectory staff, IClock clock) : IReportSource
{
    public const string Permission = "bnk.reports.view";

    private static readonly ReportParameter From = new("from", "From", ReportParameterType.Date, Required: true);

    private static readonly ReportParameter To = new("to", "To", ReportParameterType.Date, Required: true);

    private static ReportColumn Num(string key, string label) => new(key, label, ReportColumnType.Number);

    private static ReportColumn Money(string key, string label) => new(key, label, ReportColumnType.Money);

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("bnk.access_register", "Core banking access on a date", "bnk", Permission, "Staff with an active core banking user at the end of the day, with branch and roles (from completed requests).",
            [new("date", "As at", ReportParameterType.Date, Required: true)],
            [new("staff", "Staff"), new("name", "Name"), new("user", "Core user"), new("branch", "Branch"), new("roles", "Roles"), new("since", "Since", ReportColumnType.Date), new("request", "Last request")]),
        new("bnk.leavers", "Leavers with access", "bnk", Permission, "Staff who left in HR but whose core banking user is still active.", [],
            [new("staff", "Staff"), new("name", "Name"), new("exit", "Left", ReportColumnType.Date), Num("days", "Days since"), new("user", "Core user"), new("request", "Open request"), new("status", "Request status")]),
        new("bnk.requests", "Access requests", "bnk", Permission, "Requests raised between two days, with maker, checker and outcome.", [From, To],
            [new("number", "Request"), new("kind", "Kind"), new("reason", "Reason"), new("staff", "Staff"), new("name", "Name"), new("branch", "Branch"), new("roles", "Roles"),
                new("status", "Status"), new("requestedBy", "Raised by"), new("approvedBy", "Approved by"), new("completed", "Completed", ReportColumnType.Date), new("error", "Error")]),
        new("bnk.gl_batches", "Core banking GL batches", "bnk", Permission, "Daily GL totals imported between two days, and their ledger journals.", [From, To],
            [new("date", "Business date", ReportColumnType.Date), Num("lines", "Lines"), Money("debit", "Debit"), Money("credit", "Credit"), new("status", "Status"), new("journal", "Journal")]),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        switch (code)
        {
            case "bnk.access_register":
                var date = args.Date("date")!.Value;
                var end = new DateTimeOffset(date.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var done = await store.ListAsync<AccessRequest>(r => r.Status == AccessStatus.Done && r.CompletedAt < end, cancellationToken);
                var rows = done.GroupBy(r => r.StaffCode).Select(g => g.OrderBy(r => r.CompletedAt).ThenBy(r => r.Number).Last())
                    .Where(r => r.Kind != AccessKind.Disable).OrderBy(r => r.StaffCode)
                    .Select(r => (IReadOnlyList<object?>)[r.StaffCode, r.Name, r.CoreUserId, r.CoreBranchCode, r.Roles, DateOnly.FromDateTime(r.CompletedAt!.Value.UtcDateTime), r.Number]).ToList();
                return new ReportDataset(rows, Notes: [$"{rows.Count} active users at the end of {date:yyyy-MM-dd}."]);
            case "bnk.leavers":
                var today = clock.Today;
                var users = (await store.ListAsync<CoreUser>(u => u.Status == CoreUserStatus.Active, cancellationToken)).ToDictionary(u => u.StaffCode);
                var open = (await store.ListAsync<AccessRequest>(r => r.Status == AccessStatus.PendingApproval || r.Status == AccessStatus.Approved || r.Status == AccessStatus.Failed,
                    cancellationToken)).ToDictionary(r => r.StaffCode);
                return new ReportDataset([.. (await staff.ListAsync(cancellationToken))
                    .Where(p => p.ExitDate < today && users.ContainsKey(p.Code.Trim().ToUpperInvariant())).OrderBy(p => p.ExitDate)
                    .Select(p => (p, Code: p.Code.Trim().ToUpperInvariant()))
                    .Select(x => (IReadOnlyList<object?>)[x.Code, x.p.Name, x.p.ExitDate, today.DayNumber - x.p.ExitDate!.Value.DayNumber, users[x.Code].CoreUserId,
                        open.GetValueOrDefault(x.Code)?.Number, open.GetValueOrDefault(x.Code)?.Status.ToString()])]);
            case "bnk.requests":
                var (from, to) = (args.Date("from")!.Value, args.Date("to")!.Value);
                var (start, stop) = (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
                return new ReportDataset([.. (await store.ListAsync<AccessRequest>(r => r.CreatedAt >= start && r.CreatedAt < stop, cancellationToken)).OrderBy(r => r.Number)
                    .Select(r => (IReadOnlyList<object?>)[r.Number, r.Kind.ToString(), r.Reason.ToString(), r.StaffCode, r.Name, r.CoreBranchCode, r.Roles, r.Status.ToString(),
                        r.RequestedBy, r.ApprovedBy, r.CompletedAt is { } c ? DateOnly.FromDateTime(c.UtcDateTime) : null, r.LastError])]);
            default:
                var (f, t) = (args.Date("from")!.Value, args.Date("to")!.Value);
                var batches = (await store.ListAsync<CoreGlBatch>(b => b.BusinessDate >= f && b.BusinessDate <= t, cancellationToken)).OrderBy(b => b.BusinessDate).ToList();
                return new ReportDataset([.. batches.Select(b => (IReadOnlyList<object?>)[b.BusinessDate, b.Lines.Count, b.Debit, b.Credit, b.Status.ToString(), b.JournalNumber])],
                    [null, batches.Sum(b => b.Lines.Count), batches.Sum(b => b.Debit), batches.Sum(b => b.Credit), null, null]);
        }
    }
}
