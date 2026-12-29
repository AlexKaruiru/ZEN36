using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Projects.Application;

/// <summary>Submitted time, one line per person and project: whoever approves does so by the week, not by the hour.</summary>
public sealed class ProjectWaiting(IProjectRepository store, ICurrentUser user) : IWaitingSource
{
    public async Task<IReadOnlyList<WaitingApproval>> WaitingAsync(bool mine, CancellationToken cancellationToken)
    {
        bool IsMe(string? name) => string.Equals(name, user.UserName, StringComparison.OrdinalIgnoreCase);
        var time = (await store.ListAsync<TimeEntry>(t => t.Status == TimeStatus.Submitted, cancellationToken)).Where(t => IsMe(t.Person) == mine).ToList();
        if (time.Count == 0)
        {
            return [];
        }

        var projects = (await store.ListAsync<Project>(null, cancellationToken))
            .Where(p => mine || (user.CanSeeOrgUnit(p.Branch) && (user.HasPermission(ProjectService.ApprovePermission) || IsMe(p.Manager)))).ToDictionary(p => p.Id);
        return
        [
            .. time.Where(t => projects.ContainsKey(t.ProjectId)).GroupBy(t => (t.ProjectId, t.Person)).Select(g => new WaitingApproval(
                "prj.time", projects[g.Key.ProjectId].Code, projects[g.Key.ProjectId].Name, null, null, mine ? "/projects/time" : "/projects/approvals", g.Key.Person,
                g.Min(t => t.ModifiedAt ?? t.CreatedAt))),
        ];
    }
}
