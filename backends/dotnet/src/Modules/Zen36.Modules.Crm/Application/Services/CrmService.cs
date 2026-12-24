using Microsoft.Extensions.Options;
using Zen36.Modules.Crm.Application.Dtos;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.Modules.Crm.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Crm.Application.Services;

/// <summary>
/// Accounts, contacts, leads (qualify, disqualify, convert to account + contact + opportunity), the opportunity pipeline,
/// activities and service tickets. CRM posts nothing to the ledger; a won opportunity becomes a sales quote/order in Sales.
/// </summary>
// Not yet: campaigns, lead scoring/assignment rules, e-mail/calendar sync, won opportunity -> Sales quote, AR customer creation, customer portal.
public sealed class CrmService(
    ICrmRepository store,
    ICrmUnitOfWork unitOfWork,
    IClock clock,
    ICurrentUser currentUser,
    IUserDirectory users,
    IOptionsMonitor<CrmOptions> options) : ICrmService
{
    /// <summary>Without it, an opportunity shows only to its owner and to who entered it; without an owner, to everyone.</summary>
    public const string AllOpportunities = "crm.opportunities.view_all";

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    private string? VisibleTo => currentUser.HasPermission(AllOpportunities) ? null : currentUser.UserName ?? string.Empty;

    private bool Sees(Opportunity o) => VisibleTo is not { } me || o.Owner is null || Same(o.Owner, me) || Same(o.CreatedBy, me);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private async Task<Opportunity?> FindOpportunityAsync(Guid id, bool track, CancellationToken cancellationToken) =>
        await store.GetOpportunityAsync(id, track, cancellationToken) is { } o && Sees(o) ? o : null;

    public async Task<CrmChoicesDto> ChoicesAsync(CancellationToken cancellationToken) => new(
        [.. (await users.ListActiveAsync(cancellationToken)).Select(u => new CrmPersonDto(u.UserName, u.DisplayName))], options.CurrentValue.CurrencyCode);

    public async Task<IReadOnlyList<AccountDto>> ListAccountsAsync(string? search, CancellationToken cancellationToken) =>
        (await store.ListAccountsAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), cancellationToken)).Select(a => a.ToDto()).ToList();

    public async Task<Result<AccountDto>> GetAccountAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetAccountAsync(id, cancellationToken) is { } a ? a.ToDto() : CrmErrors.AccountNotFound(id);

    public async Task<Result<AccountDto>> CreateAccountAsync(CreateAccountRequest r, CancellationToken cancellationToken)
    {
        var created = CrmAccount.Create(r.Name, r.Industry, r.Email, r.Phone, r.Website, r.Owner, r.CustomerCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await store.AccountNameExistsAsync(created.Value.Name, null, cancellationToken))
        {
            return CrmErrors.AccountNameTaken(created.Value.Name);
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? created.Value.ToDto() : CrmErrors.AccountNameTaken(created.Value.Name);
    }

    public Task<Result<AccountDto>> UpdateAccountAsync(Guid id, CreateAccountRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<AccountDto>(async ct =>
        {
            await unitOfWork.LockAsync<CrmAccount>([id], ct);
            if (await store.GetAccountAsync(id, ct) is not { } account)
            {
                return CrmErrors.AccountNotFound(id);
            }

            var done = account.Change(r.Name, r.Industry, r.Email, r.Phone, r.Website, r.Owner, r.CustomerCode);
            if (done.IsFailure)
            {
                return done.Error;
            }

            var name = account.Name;
            return !await store.AccountNameExistsAsync(name, id, ct) && await unitOfWork.TrySaveChangesAsync(ct) ? account.ToDto() : CrmErrors.AccountNameTaken(name);
        }, cancellationToken);

    public async Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? accountId, CancellationToken cancellationToken) =>
        (await store.ListContactsAsync(accountId, cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<ContactDto>> CreateContactAsync(CreateContactRequest r, CancellationToken cancellationToken)
    {
        if (r.AccountId is { } accountId && await store.GetAccountAsync(accountId, cancellationToken) is null)
        {
            return CrmErrors.AccountNotFound(accountId);
        }

        var created = Contact.Create(r.AccountId, r.FullName, r.JobTitle, r.Email, r.Phone);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.ToDto();
    }

    public Task<Result<ContactDto>> UpdateContactAsync(Guid id, UpdateContactRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ContactDto>(async ct =>
        {
            await unitOfWork.LockAsync<Contact>([id], ct);
            if (await store.GetContactAsync(id, ct) is not { } contact)
            {
                return CrmErrors.ContactNotFound(id);
            }

            var done = contact.Change(r.FullName, r.JobTitle, r.Email, r.Phone);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return contact.ToDto();
        }, cancellationToken);

    public async Task<IReadOnlyList<LeadDto>> ListLeadsAsync(bool openOnly, CancellationToken cancellationToken) =>
        (await store.ListLeadsAsync(openOnly, cancellationToken)).Select(l => l.ToDto()).ToList();

    public async Task<Result<LeadDto>> GetLeadAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetLeadAsync(id, false, cancellationToken) is { } l ? l.ToDto() : CrmErrors.LeadNotFound(id);

    public Task<Result<LeadDto>> CreateLeadAsync(CreateLeadRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LeadDto>(async ct =>
        {
            var number = $"LEAD-{await unitOfWork.NextNumberAsync("LEAD", ct):D6}";
            var created = Lead.Create(number, r.FullName, r.Company, r.Email, r.Phone, r.Source, r.Owner, r.EstimatedValue);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto();
        }, cancellationToken);

    public Task<Result<LeadDto>> UpdateLeadAsync(Guid id, CreateLeadRequest r, CancellationToken cancellationToken) =>
        WithLeadAsync(id, (l, _) => Task.FromResult(l.Change(r.FullName, r.Company, r.Email, r.Phone, r.Source, r.Owner, r.EstimatedValue)), cancellationToken);

    public Task<Result<LeadDto>> QualifyLeadAsync(Guid id, CancellationToken cancellationToken) =>
        WithLeadAsync(id, (l, _) => Task.FromResult(l.Qualify()), cancellationToken);

    public Task<Result<LeadDto>> DisqualifyLeadAsync(Guid id, DisqualifyLeadRequest request, CancellationToken cancellationToken) =>
        WithLeadAsync(id, (l, _) => Task.FromResult(l.Disqualify(request.Reason)), cancellationToken);

    /// <summary>One transaction: account (existing or new) + contact + optional opportunity, then the lead points at them.</summary>
    public Task<Result<LeadDto>> ConvertLeadAsync(Guid id, ConvertLeadRequest r, CancellationToken cancellationToken) =>
        WithLeadAsync(id, async (lead, ct) =>
        {
            if (lead.IsClosed)
            {
                return CrmErrors.LeadClosed(lead.Number);
            }

            CrmAccount account;
            if (r.AccountId is { } accountId)
            {
                if (await store.GetAccountAsync(accountId, ct) is not { } existing)
                {
                    return CrmErrors.AccountNotFound(accountId);
                }

                account = existing;
            }
            else
            {
                var made = CrmAccount.Create(lead.Company ?? lead.FullName, null, lead.Company is null ? lead.Email : null, lead.Phone, null, lead.Owner, null);
                if (made.IsFailure)
                {
                    return made.Error;
                }

                if (await store.AccountNameExistsAsync(made.Value.Name, null, ct))
                {
                    return CrmErrors.AccountNameTaken(made.Value.Name); // pick the existing account (AccountId) instead
                }

                account = made.Value;
                store.Add(account);
            }

            var contact = Contact.Create(account.Id, lead.FullName, null, lead.Email, lead.Phone);
            if (contact.IsFailure)
            {
                return contact.Error;
            }

            store.Add(contact.Value);

            Guid? opportunityId = null;
            if (!string.IsNullOrWhiteSpace(r.OpportunityTitle))
            {
                var number = $"OPP-{await unitOfWork.NextNumberAsync("OPP", ct):D6}";
                var opp = Opportunity.Create(
                    number, account.Id, r.OpportunityTitle, r.Amount ?? lead.EstimatedValue ?? 0m, r.CurrencyCode ?? string.Empty, OpportunityStage.Qualification, null,
                    r.ExpectedClose, lead.Owner);
                if (opp.IsFailure)
                {
                    return opp.Error;
                }

                store.Add(opp.Value);
                opportunityId = opp.Value.Id;
            }

            return lead.MarkConverted(account.Id, contact.Value.Id, opportunityId);
        }, cancellationToken);

    public async Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken) =>
        await ToDtosAsync(await store.ListOpportunitiesAsync(accountId, openOnly, VisibleTo, cancellationToken), cancellationToken);

    public async Task<Result<OpportunityDto>> GetOpportunityAsync(Guid id, CancellationToken cancellationToken) =>
        await FindOpportunityAsync(id, false, cancellationToken) is { } o ? (await ToDtosAsync([o], cancellationToken))[0] : CrmErrors.OpportunityNotFound(id);

    public Task<Result<OpportunityDto>> CreateOpportunityAsync(CreateOpportunityRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<OpportunityDto>(async ct =>
        {
            if (await store.GetAccountAsync(r.AccountId, ct) is null)
            {
                return CrmErrors.AccountNotFound(r.AccountId);
            }

            var number = $"OPP-{await unitOfWork.NextNumberAsync("OPP", ct):D6}";
            var created = Opportunity.Create(number, r.AccountId, r.Title, r.Amount, r.CurrencyCode, r.Stage, r.Probability, r.ExpectedClose, r.Owner);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return (await ToDtosAsync([created.Value], ct))[0];
        }, cancellationToken);

    public Task<Result<OpportunityDto>> UpdateOpportunityAsync(Guid id, UpdateOpportunityRequest r, CancellationToken cancellationToken) =>
        WithOpportunityAsync(id, o => o.Change(r.Title, r.Amount, r.CurrencyCode, r.Probability, r.ExpectedClose, r.Owner), cancellationToken);

    public Task<Result<OpportunityDto>> MoveStageAsync(Guid id, MoveStageRequest request, CancellationToken cancellationToken) =>
        WithOpportunityAsync(id, o => o.MoveTo(request.Stage, request.Probability, Today, request.Note), cancellationToken);

    public Task<Result<OpportunityDto>> WinAsync(Guid id, WinOpportunityRequest? request, CancellationToken cancellationToken) =>
        WithOpportunityAsync(id, o => o.Win(Today, request?.Note), cancellationToken);

    public Task<Result<OpportunityDto>> LoseAsync(Guid id, LoseOpportunityRequest request, CancellationToken cancellationToken) =>
        WithOpportunityAsync(id, o => o.Lose(Today, request.Reason), cancellationToken);

    /// <summary>Open opportunities by stage and currency (amounts are never added across currencies).</summary>
    public async Task<IReadOnlyList<PipelineRowDto>> PipelineAsync(CancellationToken cancellationToken) =>
        (await store.ListOpportunitiesAsync(null, true, VisibleTo, cancellationToken))
            .GroupBy(o => (o.Stage, o.CurrencyCode))
            .OrderBy(g => g.Key.Stage).ThenBy(g => g.Key.CurrencyCode)
            .Select(g => new PipelineRowDto(g.Key.Stage, g.Key.CurrencyCode, g.Count(), g.Sum(o => o.Amount), g.Sum(o => o.WeightedAmount)))
            .ToList();

    public async Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(Guid? leadId, Guid? accountId, Guid? opportunityId, bool openOnly, CancellationToken cancellationToken) =>
        await ToDtosAsync(await store.ListActivitiesAsync(leadId, accountId, opportunityId, openOnly, VisibleTo, cancellationToken), cancellationToken);

    public async Task<Result<ActivityDto>> CreateActivityAsync(CreateActivityRequest r, CancellationToken cancellationToken)
    {
        var created = Activity.Create(r.Kind, r.Subject, r.Notes, r.DueOn, r.AssignedTo, r.LeadId, r.AccountId, r.OpportunityId, Today);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var missing = r switch
        {
            { LeadId: { } l } when await store.GetLeadAsync(l, false, cancellationToken) is null => CrmErrors.LeadNotFound(l),
            { AccountId: { } a } when await store.GetAccountAsync(a, cancellationToken) is null => CrmErrors.AccountNotFound(a),
            { OpportunityId: { } o } when await FindOpportunityAsync(o, false, cancellationToken) is null => CrmErrors.OpportunityNotFound(o),
            _ => null,
        };
        if (missing is not null)
        {
            return missing;
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await ToDtosAsync([created.Value], cancellationToken))[0];
    }

    public Task<Result<ActivityDto>> UpdateActivityAsync(Guid id, UpdateActivityRequest r, CancellationToken cancellationToken) =>
        WithActivityAsync(id, a => a.Change(r.Subject, r.Notes, r.DueOn, r.AssignedTo), cancellationToken);

    public Task<Result<ActivityDto>> CompleteActivityAsync(Guid id, CompleteActivityRequest request, CancellationToken cancellationToken) =>
        // A day ahead at most: the user's today may already be tomorrow in UTC.
        WithActivityAsync(id, a => request.DoneOn > Today.AddDays(1) ? CrmErrors.DoneInFuture : a.Complete(request.DoneOn ?? Today, request.Outcome), cancellationToken);

    private Task<Result<ActivityDto>> WithActivityAsync(Guid id, Func<Activity, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ActivityDto>(async ct =>
        {
            await unitOfWork.LockAsync<Activity>([id], ct);
            if (await store.GetActivityAsync(id, ct) is not { } activity
                || (activity.OpportunityId is { } o && await FindOpportunityAsync(o, false, ct) is null))
            {
                return CrmErrors.ActivityNotFound(id);
            }

            var done = action(activity);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return (await ToDtosAsync([activity], ct))[0];
        }, cancellationToken);

    public async Task<IReadOnlyList<TicketDto>> ListTicketsAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken) =>
        await ToDtosAsync(await store.ListTicketsAsync(accountId, openOnly, cancellationToken), cancellationToken);

    public async Task<Result<TicketDto>> GetTicketAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetTicketAsync(id, false, cancellationToken) is { } t ? (await ToDtosAsync([t], cancellationToken))[0] : CrmErrors.TicketNotFound(id);

    public Task<Result<TicketDto>> CreateTicketAsync(CreateTicketRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<TicketDto>(async ct =>
        {
            if (r.AccountId is { } accountId && await store.GetAccountAsync(accountId, ct) is null)
            {
                return CrmErrors.AccountNotFound(accountId);
            }

            var contact = r.ContactId is { } wanted ? await store.GetContactAsync(wanted, ct) : null;
            if (r.ContactId is { } contactId && contact is null)
            {
                return CrmErrors.ContactNotFound(contactId);
            }

            if (r.AccountId is not null && contact?.AccountId is { } other && other != r.AccountId)
            {
                return CrmErrors.ContactOfOther;
            }

            var o = options.CurrentValue;
            var hours = r.Priority switch
            {
                TicketPriority.Urgent => o.UrgentResolveHours,
                TicketPriority.High => o.HighResolveHours,
                TicketPriority.Low => o.LowResolveHours,
                _ => o.NormalResolveHours,
            };
            var number = $"TKT-{await unitOfWork.NextNumberAsync("TKT", ct):D6}";
            var created = Ticket.Create(number, r.AccountId ?? contact?.AccountId, r.ContactId, r.Subject, r.Description, r.Category, r.Priority, r.AssignedTo, clock.UtcNow, Math.Max(1, hours));
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return (await ToDtosAsync([created.Value], ct))[0];
        }, cancellationToken);

    public Task<Result<TicketDto>> AssignTicketAsync(Guid id, AssignTicketRequest request, CancellationToken cancellationToken) =>
        WithTicketAsync(id, t => t.Assign(request.AssignedTo), cancellationToken);

    public Task<Result<TicketDto>> CommentTicketAsync(Guid id, TicketCommentRequest request, CancellationToken cancellationToken) =>
        WithTicketAsync(id, t => t.AddComment(request.Body, request.IsInternal, clock.UtcNow), cancellationToken);

    public Task<Result<TicketDto>> ResolveTicketAsync(Guid id, ResolveTicketRequest request, CancellationToken cancellationToken) =>
        WithTicketAsync(id, t => t.Resolve(request.Resolution, clock.UtcNow), cancellationToken);

    public Task<Result<TicketDto>> ReopenTicketAsync(Guid id, ReopenTicketRequest request, CancellationToken cancellationToken) =>
        WithTicketAsync(id, t => t.Reopen(request.Reason, clock.UtcNow), cancellationToken);

    public Task<Result<TicketDto>> CloseTicketAsync(Guid id, CancellationToken cancellationToken) =>
        WithTicketAsync(id, t => t.Close(), cancellationToken);

    private Task<Result<LeadDto>> WithLeadAsync(Guid id, Func<Lead, CancellationToken, Task<Result>> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LeadDto>(async ct =>
        {
            await unitOfWork.LockAsync<Lead>([id], ct);
            if (await store.GetLeadAsync(id, true, ct) is not { } lead)
            {
                return CrmErrors.LeadNotFound(id);
            }

            var done = await action(lead, ct);
            if (done.IsFailure)
            {
                return done.Error;
            }

            if (!await unitOfWork.TrySaveChangesAsync(ct))
            {
                return CrmErrors.AccountNameTaken(lead.Company ?? lead.FullName);
            }

            return lead.ToDto();
        }, cancellationToken);

    private Task<Result<OpportunityDto>> WithOpportunityAsync(Guid id, Func<Opportunity, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<OpportunityDto>(async ct =>
        {
            await unitOfWork.LockAsync<Opportunity>([id], ct);
            if (await FindOpportunityAsync(id, true, ct) is not { } opportunity)
            {
                return CrmErrors.OpportunityNotFound(id);
            }

            var done = action(opportunity);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return (await ToDtosAsync([opportunity], ct))[0];
        }, cancellationToken);

    private Task<Result<TicketDto>> WithTicketAsync(Guid id, Func<Ticket, Result> action, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<TicketDto>(async ct =>
        {
            await unitOfWork.LockAsync<Ticket>([id], ct);
            if (await store.GetTicketAsync(id, true, ct) is not { } ticket)
            {
                return CrmErrors.TicketNotFound(id);
            }

            var done = action(ticket);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return (await ToDtosAsync([ticket], ct))[0];
        }, cancellationToken);

    private async Task<List<OpportunityDto>> ToDtosAsync(IReadOnlyList<Opportunity> rows, CancellationToken cancellationToken)
    {
        var names = await store.NamesAsync([.. rows.Select(o => o.AccountId).Distinct()], cancellationToken);
        return [.. rows.Select(o => o.ToDto(names))];
    }

    private async Task<List<ActivityDto>> ToDtosAsync(IReadOnlyList<Activity> rows, CancellationToken cancellationToken)
    {
        var names = await store.NamesAsync([.. rows.Select(a => a.AboutId).Distinct()], cancellationToken);
        return [.. rows.Select(a => a.ToDto(Today, names))];
    }

    private async Task<List<TicketDto>> ToDtosAsync(IReadOnlyList<Ticket> rows, CancellationToken cancellationToken)
    {
        var names = await store.NamesAsync([.. rows.SelectMany(t => new[] { t.AccountId, t.ContactId }).OfType<Guid>().Distinct()], cancellationToken);
        return [.. rows.Select(t => t.ToDto(clock.UtcNow, names))];
    }
}
