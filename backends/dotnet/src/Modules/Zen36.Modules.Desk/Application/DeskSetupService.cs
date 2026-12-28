using Microsoft.Extensions.Options;
using Zen36.Modules.Desk.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Desk.Application;

/// <summary>Categories, stages, severities and working hours. New deadlines hold for tickets made or re-graded afterwards.</summary>
public sealed class DeskSetupService(IDeskStore store, IUserDirectory users, IOptionsMonitor<DeskOptions> options)
{
    public async Task<DeskChoicesDto> ChoicesAsync(CancellationToken ct) => new(
        [.. (await users.ListActiveAsync(ct)).Select(u => new DeskPersonDto(u.UserName, u.DisplayName))],
        [.. (await CategoriesAsync(ct)).Where(c => c.IsActive)], await SeveritiesAsync(ct), options.CurrentValue.MaxFileMegabytes);

    /// <summary>With an outside sign-in provider there is no list to check against.</summary>
    internal async Task<Error?> UnknownAsync(string? userName, CancellationToken ct)
    {
        var known = await users.ListActiveAsync(ct);
        return known.Count == 0 || known.Any(u => string.Equals(u.UserName, userName?.Trim(), StringComparison.OrdinalIgnoreCase))
            ? null
            : DeskErrors.Invalid($"'{userName}' is not a user who can sign in.");
    }

    internal async Task<WorkingCalendar> CalendarAsync(CancellationToken ct) => new(
        await store.ListAsync<WorkingDay>(null, ct), (await store.ListAsync<ClosedDay>(null, ct)).Select(d => d.Date), options.CurrentValue.UtcOffset);

    public async Task<IReadOnlyList<DeskCategoryDto>> CategoriesAsync(CancellationToken ct) =>
        [.. (await store.ListAsync<TicketCategory>(null, ct)).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(Dto)];

    public async Task<Result<DeskCategoryDto>> SaveCategoryAsync(Guid? id, DeskCategoryRequest r, CancellationToken ct)
    {
        TicketCategory category;
        if (id is { } known)
        {
            if ((await store.ListAsync<TicketCategory>(c => c.Id == known, ct)).FirstOrDefault() is not { } found)
            {
                return DeskErrors.NotFound("The category");
            }

            if (found.Change(r.Name, r.EscalateTo, r.IsActive) is { IsFailure: true } bad)
            {
                return bad.Error;
            }

            category = found;
        }
        else
        {
            var made = TicketCategory.Create(r.Name, r.EscalateTo);
            if (made.IsFailure)
            {
                return made.Error;
            }

            category = made.Value;
            store.Add(category);
        }

        if (r.IsActive && await UnknownAsync(r.EscalateTo, ct) is { } unknown)
        {
            return unknown;
        }

        return await store.TrySaveChangesAsync(ct) ? Dto(category) : DeskErrors.Exists($"Category '{category.Name}'");
    }

    /// <summary>In their order, those out of use too.</summary>
    internal async Task<List<TicketStage>> OrderedStagesAsync(CancellationToken ct) => [.. (await store.ListAsync<TicketStage>(null, ct)).OrderBy(s => s.Position)];

    public async Task<IReadOnlyList<TicketStageDto>> StagesAsync(CancellationToken ct) =>
        [.. (await OrderedStagesAsync(ct)).Select(s => new TicketStageDto(s.Id, s.Name, s.Kind, s.IsActive))];

    /// <summary>All of them in the order wanted. None can be left out: tickets stand or stood there, so it goes out of use instead.</summary>
    public async Task<Result<List<TicketStageDto>>> SetStagesAsync(IReadOnlyList<TicketStageRequest> wanted, CancellationToken ct)
    {
        if (wanted.Count > 40 || wanted.Any(w => !DeskErrors.Text(w.Name, TicketStage.MaxName) || !Enum.IsDefined(w.Kind))
            || wanted.DistinctBy(w => w.Name.Trim(), StringComparer.OrdinalIgnoreCase).Count() != wanted.Count)
        {
            return DeskErrors.Invalid($"Each stage needs its own name of up to {TicketStage.MaxName} characters, and there can be 40.");
        }

        var needed = new[] { StageKind.New, StageKind.InProgress, StageKind.Solved, StageKind.Closed };
        if (needed.Any(k => !wanted.Any(w => w.Kind == k && w.IsActive)))
        {
            return DeskErrors.Invalid("Keep at least one stage in use for new, in progress, solved and closed.");
        }

        var known = (await store.ListAsync<TicketStage>(null, ct)).ToDictionary(s => s.Id);
        var ids = wanted.Where(w => w.Id is not null).Select(w => w.Id!.Value).ToList();
        if (ids.Count != known.Count || ids.Distinct().Count() != ids.Count || !ids.All(known.ContainsKey))
        {
            return DeskErrors.Busy; // someone added one meanwhile
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var w = wanted[i];
            if (w.Id is not { } id)
            {
                store.Add(new TicketStage(w.Name.Trim(), w.Kind, i + 1, w.IsActive));
            }
            else if (known[id].Kind != w.Kind)
            {
                return DeskErrors.Invalid("What a stage means cannot change. Add a new one and take this one out of use.");
            }
            else
            {
                known[id].Change(w.Name.Trim(), i + 1, w.IsActive);
            }
        }

        return await store.TrySaveChangesAsync(ct) ? (await StagesAsync(ct)).ToList() : DeskErrors.Busy;
    }

    public async Task<IReadOnlyList<SeverityLevelDto>> SeveritiesAsync(CancellationToken ct) =>
        [.. (await store.ListAsync<SeverityLevel>(null, ct)).OrderByDescending(s => s.Severity).Select(Dto)];

    public async Task<Result<SeverityLevelDto>> SetSeverityAsync(Severity severity, SeverityLevelRequest r, CancellationToken ct)
    {
        if ((await store.ListAsync<SeverityLevel>(s => s.Severity == severity, ct)).FirstOrDefault() is not { } level)
        {
            return DeskErrors.NotFound("The severity");
        }

        if (level.Change(r.Meaning, r.AnswerHours, r.ResolveHours) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        return await store.TrySaveChangesAsync(ct) ? Dto(level) : DeskErrors.Busy;
    }

    public async Task<WorkingHoursDto> WorkingHoursAsync(CancellationToken ct) => new(
        $"UTC{(options.CurrentValue.UtcOffset < TimeSpan.Zero ? "-" : "+")}{options.CurrentValue.UtcOffset:hh\\:mm}",
        [.. (await store.ListAsync<WorkingDay>(null, ct)).OrderBy(d => ((int)d.Day + 6) % 7).Select(d => new WorkingDayDto(d.Day, d.FromTime, d.ToTime))], // Monday first
        [.. (await store.ListAsync<ClosedDay>(null, ct)).OrderBy(d => d.Date).Select(d => new ClosedDayDto(d.Date, d.Name))]);

    /// <summary>The whole week and all closed days, as they shall be.</summary>
    public async Task<Result<WorkingHoursDto>> SetWorkingHoursAsync(WorkingHoursRequest r, CancellationToken ct)
    {
        if (r.Days is not { Count: 7 } || r.Days.Select(d => d.Day).Distinct().Count() != 7 || r.Days.All(d => d.From is null))
        {
            return DeskErrors.Invalid("Give each day of the week once, with working hours on at least one.");
        }

        if (r.ClosedDays is null || r.ClosedDays.Count > 500 || r.ClosedDays.Select(d => d.Date).Distinct().Count() != r.ClosedDays.Count)
        {
            return DeskErrors.Invalid("A closed day is in the list twice, or there are more than 500.");
        }

        var days = (await store.ListAsync<WorkingDay>(null, ct)).ToDictionary(d => d.Day);
        foreach (var d in r.Days)
        {
            if (!days.TryGetValue(d.Day, out var day))
            {
                return DeskErrors.NotFound("The day");
            }

            if (day.Set(d.From, d.To) is { IsFailure: true } bad)
            {
                return bad.Error;
            }
        }

        var old = await store.ListAsync<ClosedDay>(null, ct);
        var wanted = r.ClosedDays.ToDictionary(d => d.Date, d => d.Name?.Trim());
        foreach (var gone in old.Where(o => !wanted.TryGetValue(o.Date, out var name) || name != o.Name).ToList())
        {
            store.Remove(gone);
            old.Remove(gone);
        }

        foreach (var (date, name) in wanted.Where(w => old.All(o => o.Date != w.Key)))
        {
            var made = ClosedDay.Create(date, name);
            if (made.IsFailure)
            {
                return made.Error;
            }

            store.Add(made.Value);
        }

        return await store.TrySaveChangesAsync(ct) ? await WorkingHoursAsync(ct) : DeskErrors.Busy;
    }

    private static DeskCategoryDto Dto(TicketCategory c) => new(c.Id, c.Name, c.EscalateTo, c.IsActive);

    private static SeverityLevelDto Dto(SeverityLevel s) => new(s.Severity, s.Meaning, s.AnswerHours, s.ResolveHours);
}
