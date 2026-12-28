using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Projects.Application;

/// <summary>Milestones not reached yet, for the project's manager: from a week before until a month after.</summary>
public sealed class ProjectReminders(IProjectRepository store) : IReminderSource
{
    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken) =>
    [
        .. (await store.ListAsync<Project>(p => p.Status == ProjectStatus.Active, cancellationToken))
            .SelectMany(p => p.Milestones, (p, m) => (Project: p, Milestone: m))
            .Where(x => x.Milestone.Status == MilestoneStatus.Pending && x.Milestone.DueDate <= today.AddDays(7) && x.Milestone.DueDate >= today.AddDays(-31))
            .Select(x => new Reminder("prj.milestone", $"{x.Milestone.Id}", x.Project.Code, x.Milestone.Name, x.Milestone.DueDate,
                $"/projects/{Uri.EscapeDataString(x.Project.Code)}", "prj.projects.view", x.Project.Manager)),
    ];
}
