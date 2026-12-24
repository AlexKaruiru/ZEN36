using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Projects.Application;

/// <summary>Project profitability, budget vs actual per task, timesheets and work in progress for the rpt catalogue.</summary>
public sealed class ProjectReportSource(IProjectRepository store, ProjectService projects, ICurrentUser currentUser) : IReportSource
{
    public const string Permission = "prj.reports.view";

    private static ReportColumn Num(string key, string label) => new(key, label, ReportColumnType.Number);

    private static ReportColumn Money(string key, string label) => new(key, label, ReportColumnType.Money);

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("prj.summary", "Project profitability", "prj", Permission, "Per project: budget, approved hours and cost, billed, unbilled and margin.",
            [new("status", "Status (Active, OnHold, Completed, Closed)", ReportParameterType.Text)],
            [new("project", "Project"), new("name", "Name"), new("customer", "Customer"), new("billing", "Billing"), new("status", "Status"), Money("budgetCost", "Budget cost"),
                Num("hours", "Hours"), Money("cost", "Cost"), Money("billed", "Billed"), Money("unbilled", "Unbilled"), Money("margin", "Margin"), Num("budgetUsed", "Budget used %")]),
        new("prj.tasks", "Budget vs actual by task", "prj", Permission, "Budgeted and approved hours and cost per task of a project.",
            [new("project", "Project", ReportParameterType.Text, Required: true)],
            [new("task", "Task"), new("name", "Name"), Num("budgetHours", "Budget hours"), Num("hours", "Hours"), Money("budgetCost", "Budget cost"), Money("cost", "Cost"),
                Money("variance", "Cost left")]),
        new("prj.timesheets", "Timesheets", "prj", Permission, "Approved hours between two days per person and project.",
            [new("from", "From", ReportParameterType.Date, Required: true), new("to", "To", ReportParameterType.Date, Required: true)],
            [new("person", "Person"), new("project", "Project"), Num("hours", "Hours"), Num("billableHours", "Billable hours"), Money("cost", "Cost"), Money("value", "Billable value"),
                Num("utilisation", "Billable %")]),
        new("prj.wip", "Work in progress", "prj", Permission, "Approved billable time, billable costs and reached milestones not invoiced yet.", [],
            [new("project", "Project"), new("customer", "Customer"), Money("time", "Time"), Money("costs", "Costs"), Money("milestones", "Milestones"), Money("total", "Total")]),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        var all = (await store.ListAsync<Project>(null, cancellationToken)).Where(p => currentUser.CanSeeOrgUnit(p.Branch)).OrderBy(p => p.Code).ToList();
        switch (code)
        {
            case "prj.summary":
                var status = args.Text("status");
                if (status is not null && !Enum.TryParse<ProjectStatus>(status, true, out _))
                {
                    return PrjErrors.Invalid("Status is Active, OnHold, Completed or Closed.");
                }

                var rows = new List<IReadOnlyList<object?>>();
                foreach (var p in all.Where(p => status is null || p.Status.ToString().Equals(status, StringComparison.OrdinalIgnoreCase)))
                {
                    var d = await projects.DtoAsync(p, cancellationToken);
                    rows.Add([d.Code, d.Name, d.CustomerCode, d.Billing.ToString(), d.Status.ToString(), d.BudgetCost, d.Hours, d.Cost, d.Billed, d.Unbilled,
                        d.Billed + d.Unbilled - d.Cost, d.BudgetCost == 0 ? null : decimal.Round(100m * d.Cost / d.BudgetCost, 1, MidpointRounding.AwayFromZero)]);
                }

                return new ReportDataset(rows, [null, null, null, null, null, rows.Sum(r => (decimal)r[5]!), rows.Sum(r => (decimal)r[6]!), rows.Sum(r => (decimal)r[7]!),
                    rows.Sum(r => (decimal)r[8]!), rows.Sum(r => (decimal)r[9]!), rows.Sum(r => (decimal)r[10]!), null]);
            case "prj.tasks":
                if (await projects.FindAsync(args.Text("project"), cancellationToken) is not { } project)
                {
                    return PrjErrors.NotFound("Project", args.Text("project") ?? string.Empty);
                }

                var dto = await projects.DtoAsync(project, cancellationToken);
                return new ReportDataset([.. dto.Tasks.Select(t => (IReadOnlyList<object?>)[t.Code, t.Name, t.BudgetHours, t.Hours, t.BudgetCost, t.Cost, t.BudgetCost - t.Cost])],
                    [null, null, dto.BudgetHours, dto.Hours, dto.BudgetCost, dto.Cost, dto.BudgetCost - dto.Cost]);
            case "prj.timesheets":
                var (from, to) = (args.Date("from")!.Value, args.Date("to")!.Value);
                var codes = all.ToDictionary(p => p.Id, p => p.Code);
                var time = (await store.ListAsync<TimeEntry>(t => t.Status == TimeStatus.Approved && t.WorkDate >= from && t.WorkDate <= to, cancellationToken))
                    .Where(t => codes.ContainsKey(t.ProjectId)).ToList();
                return new ReportDataset([.. time.GroupBy(t => (t.Person, Project: codes[t.ProjectId])).OrderBy(g => g.Key.Person).ThenBy(g => g.Key.Project)
                    .Select(g => (IReadOnlyList<object?>)[g.Key.Person, g.Key.Project, g.Sum(t => t.Hours), g.Where(t => t.Billable).Sum(t => t.Hours), g.Sum(t => t.Cost),
                        g.Sum(t => t.Value), decimal.Round(100m * g.Where(t => t.Billable).Sum(t => t.Hours) / g.Sum(t => t.Hours), 1, MidpointRounding.AwayFromZero)])],
                    [null, null, time.Sum(t => t.Hours), time.Where(t => t.Billable).Sum(t => t.Hours), time.Sum(t => t.Cost), time.Sum(t => t.Value), null]);
            default:
                var wip = new List<IReadOnlyList<object?>>();
                foreach (var p in all.Where(p => p.Billing != BillingMethod.NonBillable))
                {
                    var (t, c, _) = await projects.UnbilledAsync(p, null, cancellationToken);
                    var m = p.Milestones.Where(x => x.Status == MilestoneStatus.Reached).Sum(x => x.Amount);
                    var (tv, cv) = (t.Sum(x => x.Value), c.Sum(x => x.BillAmount));
                    if (tv + cv + m != 0)
                    {
                        wip.Add([p.Code, p.CustomerCode, tv, cv, m, tv + cv + m]);
                    }
                }

                return new ReportDataset(wip, [null, null, wip.Sum(r => (decimal)r[2]!), wip.Sum(r => (decimal)r[3]!), wip.Sum(r => (decimal)r[4]!), wip.Sum(r => (decimal)r[5]!)]);
        }
    }
}
