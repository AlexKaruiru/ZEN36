using Microsoft.Extensions.Options;
using Zen36.Modules.Crm;
using Zen36.Modules.Crm.Application.Dtos;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.Modules.Crm.Application.Services;
using Zen36.Modules.Crm.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Crm;

/// <summary>Leads, conversion, pipeline, activities and tickets with in-memory fakes. Real SQL and triggers need PostgreSQL (see TEST_LOG).</summary>
public sealed class CrmTests
{
    private readonly Store store = new();
    private readonly Clock clock = new();
    private readonly User user = new();

    private static CancellationToken Ct => CancellationToken.None;

    private CrmService Service => new(store, store, clock, user, new People(), new Options());

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static CreateLeadRequest Lead(string company = "Tumaini Hardware") =>
        new("Grace Wanjiru", company, "Grace@Tumaini.co.ke", "+254700000001", "Website", "sales1", 450_000m);

    [Fact]
    public async Task Lead_converts_to_account_contact_and_opportunity_once()
    {
        var lead = Ok(await Service.CreateLeadAsync(Lead(), Ct));
        Assert.Equal(("LEAD-000001", LeadStatus.New, "grace@tumaini.co.ke"), (lead.Number, lead.Status, lead.Email));
        Assert.Equal(LeadStatus.Qualified, Ok(await Service.QualifyLeadAsync(lead.Id, Ct)).Status);

        var converted = Ok(await Service.ConvertLeadAsync(lead.Id, new(null, "POS rollout, 3 branches", null, "KES", new(2027, 6, 30)), Ct));
        Assert.Equal(LeadStatus.Converted, converted.Status);
        var account = Assert.Single(store.Accounts);
        Assert.Equal(("Tumaini Hardware", account.Id), (account.Name, converted.AccountId!.Value));
        Assert.Equal(account.Id, Assert.Single(store.Contacts).AccountId);
        var opp = Assert.Single(store.Opportunities);
        Assert.Equal(("OPP-000001", 450_000m, OpportunityStage.Qualification, 25), (opp.Number, opp.Amount, opp.Stage, opp.Probability));

        Assert.Equal("crm.lead_closed", (await Service.ConvertLeadAsync(lead.Id, new(null, null, null, null, null), Ct)).Error.Code);
        Assert.Equal("crm.lead_closed", (await Service.DisqualifyLeadAsync(lead.Id, new("dup"), Ct)).Error.Code);

        // Same company again: converting must pick the existing account, not make a second one.
        var again = Ok(await Service.CreateLeadAsync(Lead("tumaini hardware"), Ct));
        Assert.Equal("crm.account_name_taken", (await Service.ConvertLeadAsync(again.Id, new(null, null, null, null, null), Ct)).Error.Code);
        Assert.Single(store.Contacts); // failed convert left nothing behind
        Assert.Equal(account.Id, Ok(await Service.ConvertLeadAsync(again.Id, new(account.Id, null, null, null, null), Ct)).AccountId);
        Assert.Single(store.Opportunities);
    }

    [Fact]
    public async Task Opportunity_moves_through_stages_and_pipeline_adds_by_stage_and_currency()
    {
        var acc = Ok(await Service.CreateAccountAsync(new("Baraka Clinics", "Health", null, null, null, "sales1", null), Ct));
        Assert.Equal("crm.account_name_taken", (await Service.CreateAccountAsync(new("BARAKA CLINICS", null, null, null, null, null, null), Ct)).Error.Code);

        var a = Ok(await Service.CreateOpportunityAsync(new(acc.Id, "Pharmacy stock", 200_000m, "kes", OpportunityStage.Prospecting, null, null, null), Ct));
        var b = Ok(await Service.CreateOpportunityAsync(new(acc.Id, "Ward beds", 100_000m, "KES", OpportunityStage.Proposal, null, null, null), Ct));
        var c = Ok(await Service.CreateOpportunityAsync(new(acc.Id, "Imaging", 10_000m, "USD", OpportunityStage.Proposal, 60, null, null), Ct));
        Assert.Equal("crm.stage_invalid", (await Service.CreateOpportunityAsync(new(acc.Id, "x", 1m, "KES", OpportunityStage.Won, null, null, null), Ct)).Error.Code);

        var moved = Ok(await Service.MoveStageAsync(a.Id, new(OpportunityStage.Negotiation, null, "Price agreed"), Ct));
        Assert.Equal((75, 150_000m), (moved.Probability, moved.WeightedAmount));
        Assert.Equal((OpportunityStage.Prospecting, OpportunityStage.Negotiation), (moved.History[0].FromStage, moved.History[0].ToStage));
        Assert.Equal("crm.stage_invalid", (await Service.MoveStageAsync(a.Id, new(OpportunityStage.Won, null, null), Ct)).Error.Code);

        var lost = Ok(await Service.LoseAsync(b.Id, new("Went with competitor"), Ct));
        Assert.Equal((OpportunityStage.Lost, 0, new DateOnly(2027, 4, 10)), (lost.Stage, lost.Probability, lost.ClosedOn!.Value));
        Assert.Equal("crm.opportunity_closed", (await Service.WinAsync(b.Id, null, Ct)).Error.Code);

        var pipeline = await Service.PipelineAsync(Ct);
        Assert.Equal(
            [(OpportunityStage.Proposal, "USD", 1, 10_000m, 6_000m), (OpportunityStage.Negotiation, "KES", 1, 200_000m, 150_000m)],
            pipeline.Select(p => (p.Stage, p.CurrencyCode, p.Count, p.Amount, p.WeightedAmount)).ToList());

        Assert.Equal(OpportunityStage.Won, Ok(await Service.WinAsync(c.Id, new("PO received"), Ct)).Stage);
        Assert.Single(await Service.PipelineAsync(Ct));
    }

    [Fact]
    public async Task Activity_needs_one_target_and_completes_once()
    {
        Assert.Equal("crm.email_invalid", (await Service.CreateAccountAsync(new("Upendo Sacco", null, "bad email", null, null, null, null), Ct)).Error.Code);
        var account = Ok(await Service.CreateAccountAsync(new("Upendo Sacco", null, "info@upendo.co.ke", null, null, null, "c001"), Ct));
        Assert.Equal("C001", account.CustomerCode);

        Assert.Equal("crm.activity_target_required", (await Service.CreateActivityAsync(new(ActivityKind.Call, "Intro", null, null, null, null, null, null), Ct)).Error.Code);
        Assert.Equal("crm.lead_not_found", (await Service.CreateActivityAsync(new(ActivityKind.Call, "Intro", null, null, null, Guid.NewGuid(), null, null), Ct)).Error.Code);

        var call = Ok(await Service.CreateActivityAsync(new(ActivityKind.Call, "Demo follow-up", null, new(2027, 4, 8), "sales1", null, account.Id, null), Ct));
        Assert.True(call.Overdue);
        var note = Ok(await Service.CreateActivityAsync(new(ActivityKind.Note, "Board meets in May", null, null, null, null, account.Id, null), Ct));
        Assert.Equal(new DateOnly(2027, 4, 10), note.DoneOn);

        Assert.Single(await Service.ListActivitiesAsync(null, account.Id, null, true, Ct));
        var done = Ok(await Service.CompleteActivityAsync(call.Id, new(null, "Wants a quote"), Ct));
        Assert.Equal((new DateOnly(2027, 4, 10), false), (done.DoneOn!.Value, done.Overdue));
        Assert.Equal("crm.activity_done", (await Service.CompleteActivityAsync(call.Id, new(null, null), Ct)).Error.Code);
        Assert.Empty(await Service.ListActivitiesAsync(null, account.Id, null, true, Ct));
    }

    [Fact]
    public async Task Ticket_due_time_follows_priority_and_lifecycle_is_enforced()
    {
        var t = Ok(await Service.CreateTicketAsync(new(null, null, "Till receipt printer offline", "Branch 2", "Hardware", TicketPriority.High, null), Ct));
        Assert.Equal(("TKT-000001", TicketStatus.Open, clock.UtcNow.AddHours(8)), (t.Number, t.Status, t.DueAt));
        Assert.Equal("crm.ticket_status_invalid", (await Service.CloseTicketAsync(t.Id, Ct)).Error.Code);

        Assert.Equal(TicketStatus.InProgress, Ok(await Service.AssignTicketAsync(t.Id, new("support1"), Ct)).Status);
        Ok(await Service.CommentTicketAsync(t.Id, new("Replaced cable", true), Ct));
        var resolved = Ok(await Service.ResolveTicketAsync(t.Id, new("Cable replaced"), Ct));
        Assert.Equal((TicketStatus.Resolved, false), (resolved.Status, resolved.Overdue));

        clock.Now = clock.Now.AddHours(10); // past the resolve-by time
        var reopened = Ok(await Service.ReopenTicketAsync(t.Id, new("Still offline"), Ct));
        Assert.Equal((TicketStatus.InProgress, true, 2), (reopened.Status, reopened.Overdue, reopened.Comments.Count));
        Ok(await Service.ResolveTicketAsync(t.Id, new("Printer swapped"), Ct));
        Assert.Equal(TicketStatus.Closed, Ok(await Service.CloseTicketAsync(t.Id, Ct)).Status);
        Assert.Equal("crm.ticket_status_invalid", (await Service.CommentTicketAsync(t.Id, new("late note", false), Ct)).Error.Code);
        Assert.Empty(await Service.ListTicketsAsync(null, true, Ct));

        Assert.Equal("crm.account_not_found", (await Service.CreateTicketAsync(new(Guid.NewGuid(), null, "x", null, null, TicketPriority.Low, null), Ct)).Error.Code);
    }

    [Fact]
    public async Task Details_can_be_corrected_until_the_record_is_closed()
    {
        var account = Ok(await Service.CreateAccountAsync(new("Baraka", null, null, null, null, null, null), Ct));
        Ok(await Service.CreateAccountAsync(new("Upendo", null, null, null, null, null, null), Ct));
        Assert.Equal("Baraka Clinics", Ok(await Service.UpdateAccountAsync(account.Id, new("Baraka Clinics", "Health", null, null, null, null, null), Ct)).Name);
        Assert.Equal("crm.email_invalid", (await Service.UpdateAccountAsync(account.Id, new("Baraka Clinics", null, "bad", null, null, null, null), Ct)).Error.Code);
        var contact = Ok(await Service.CreateContactAsync(new(account.Id, "Sam", null, null, null), Ct));
        Assert.Equal((account.Id, "Director"), (Ok(await Service.UpdateContactAsync(contact.Id, new("Sam K", "Director", null, null), Ct)) is var c ? (c.AccountId!.Value, c.JobTitle) : default));

        var lead = Ok(await Service.CreateLeadAsync(Lead(), Ct));
        Assert.Equal("Referral", Ok(await Service.UpdateLeadAsync(lead.Id, Lead() with { Source = "Referral" }, Ct)).Source);
        Ok(await Service.DisqualifyLeadAsync(lead.Id, new("No budget"), Ct));
        Assert.Equal("crm.lead_closed", (await Service.UpdateLeadAsync(lead.Id, Lead(), Ct)).Error.Code);

        var opp = Ok(await Service.CreateOpportunityAsync(new(account.Id, "Beds", 100m, "KES", OpportunityStage.Proposal, null, null, null), Ct));
        var changed = Ok(await Service.UpdateOpportunityAsync(opp.Id, new("Ward beds", 200m, "kes", 60, null, null), Ct));
        Assert.Equal(("Ward beds", "KES", 120m, "Baraka Clinics", OpportunityStage.Proposal), (changed.Title, changed.CurrencyCode, changed.WeightedAmount, changed.AccountName, changed.Stage));
        Ok(await Service.WinAsync(opp.Id, null, Ct));
        Assert.Equal("crm.opportunity_closed", (await Service.UpdateOpportunityAsync(opp.Id, new("x", 1m, "KES", null, null, null), Ct)).Error.Code);

        var call = Ok(await Service.CreateActivityAsync(new(ActivityKind.Call, "Call", null, null, null, null, account.Id, null), Ct));
        var moved = Ok(await Service.UpdateActivityAsync(call.Id, new("Call again", null, new(2027, 4, 20), "sales1"), Ct));
        Assert.Equal(("Call again", "Baraka Clinics"), (moved.Subject, moved.About));
        Assert.Equal("crm.done_in_future", (await Service.CompleteActivityAsync(call.Id, new(new(2027, 4, 12), null), Ct)).Error.Code);
        Ok(await Service.CompleteActivityAsync(call.Id, new(null, null), Ct));
        Assert.Equal("crm.activity_done", (await Service.UpdateActivityAsync(call.Id, new("x", null, null, null), Ct)).Error.Code);
    }

    [Fact]
    public async Task Opportunities_of_others_show_only_with_the_permission()
    {
        var account = Ok(await Service.CreateAccountAsync(new("Baraka", null, null, null, null, null, null), Ct));
        CreateOpportunityRequest For(string? owner) => new(account.Id, "Deal", 100m, "KES", OpportunityStage.Proposal, null, null, owner);
        var theirs = Ok(await Service.CreateOpportunityAsync(For("bob"), Ct));
        var mine = Ok(await Service.CreateOpportunityAsync(For("Ann"), Ct));
        var nobodys = Ok(await Service.CreateOpportunityAsync(For(null), Ct));
        var call = Ok(await Service.CreateActivityAsync(new(ActivityKind.Call, "Call", null, null, null, null, null, theirs.Id), Ct));

        (user.UserName, user.SeesAll) = ("ann", false);
        Ok(await Service.GetOpportunityAsync(mine.Id, Ct));
        Ok(await Service.WinAsync(nobodys.Id, null, Ct));
        Assert.Equal("crm.opportunity_not_found", (await Service.GetOpportunityAsync(theirs.Id, Ct)).Error.Code);
        Assert.Equal("crm.opportunity_not_found", (await Service.WinAsync(theirs.Id, null, Ct)).Error.Code);
        Assert.Equal("crm.opportunity_not_found", (await Service.CreateActivityAsync(new(ActivityKind.Call, "Hi", null, null, null, null, null, theirs.Id), Ct)).Error.Code);
        Assert.Equal("crm.activity_not_found", (await Service.CompleteActivityAsync(call.Id, new(null, null), Ct)).Error.Code);
    }

    [Fact]
    public async Task A_ticket_takes_the_account_of_its_contact()
    {
        var one = Ok(await Service.CreateAccountAsync(new("One", null, null, null, null, null, null), Ct));
        var two = Ok(await Service.CreateAccountAsync(new("Two", null, null, null, null, null, null), Ct));
        var contact = Ok(await Service.CreateContactAsync(new(one.Id, "Sam", null, null, null), Ct));
        CreateTicketRequest ticket = new(null, contact.Id, "Help", null, null, TicketPriority.Low, null);
        var made = Ok(await Service.CreateTicketAsync(ticket, Ct));
        Assert.Equal((one.Id, "One", "Sam"), (made.AccountId!.Value, made.AccountName, made.ContactName));
        Assert.Equal("crm.contact_of_other", (await Service.CreateTicketAsync(ticket with { AccountId = two.Id }, Ct)).Error.Code);
    }

    private sealed class User : ICurrentUser
    {
        public string? UserName { get; set; } = "manager";

        public bool SeesAll { get; set; } = true;

        public bool HasPermission(string permission) => SeesAll || permission != CrmService.AllOpportunities;
    }

    private sealed class People : IUserDirectory
    {
        public Task<IReadOnlyList<UserNameInfo>> ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<UserNameInfo>>([new("ann", "Ann")]);
    }

    private sealed class Store : ICrmRepository, ICrmUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<CrmAccount> Accounts { get; } = [];

        public List<Contact> Contacts { get; } = [];

        public List<Lead> Leads { get; } = [];

        public List<Opportunity> Opportunities { get; } = [];

        public List<Activity> Activities { get; } = [];

        public List<Ticket> Tickets { get; } = [];

        public Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(Accounts.Select(a => (a.Id, a.Name)).Concat(Contacts.Select(c => (c.Id, c.FullName)))
                .Concat(Leads.Select(l => (l.Id, l.FullName))).Concat(Opportunities.Select(o => (o.Id, o.Title))).Where(x => ids.Contains(x.Id)).ToDictionary(x => x.Id, x => x.Item2));

        public Task<IReadOnlyList<CrmAccount>> ListAccountsAsync(string? search, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CrmAccount>>(Accounts.Where(a => search == null || a.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList());

        public Task<CrmAccount?> GetAccountAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Accounts.SingleOrDefault(a => a.Id == id));

        public Task<bool> AccountNameExistsAsync(string name, Guid? exceptId, CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.Any(a => a.Id != exceptId && string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)));

        public void Add(CrmAccount account) => Accounts.Add(account);

        public Task<IReadOnlyList<Contact>> ListContactsAsync(Guid? accountId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Contact>>(Contacts.Where(c => accountId == null || c.AccountId == accountId).ToList());

        public Task<Contact?> GetContactAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Contacts.SingleOrDefault(c => c.Id == id));

        public void Add(Contact contact) => Contacts.Add(contact);

        public Task<IReadOnlyList<Lead>> ListLeadsAsync(bool openOnly, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Lead>>(Leads.Where(l => !openOnly || !l.IsClosed).ToList());

        public Task<Lead?> GetLeadAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Leads.SingleOrDefault(l => l.Id == id));

        public void Add(Lead lead) => Leads.Add(lead);

        public Task<IReadOnlyList<Opportunity>> ListOpportunitiesAsync(Guid? accountId, bool openOnly, string? visibleTo, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Opportunity>>(Opportunities.Where(o => (accountId == null || o.AccountId == accountId) && (!openOnly || !o.IsClosed) && (visibleTo == null || o.Owner == null || o.Owner == visibleTo)).ToList());

        public Task<Opportunity?> GetOpportunityAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Opportunities.SingleOrDefault(o => o.Id == id));

        public void Add(Opportunity opportunity) => Opportunities.Add(opportunity);

        public Task<IReadOnlyList<Activity>> ListActivitiesAsync(Guid? leadId, Guid? accountId, Guid? opportunityId, bool openOnly, string? visibleTo, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Activity>>(Activities.Where(a =>
                (leadId == null || a.LeadId == leadId) && (accountId == null || a.AccountId == accountId) && (opportunityId == null || a.OpportunityId == opportunityId)
                && (!openOnly || a.DoneOn == null)).ToList());

        public Task<Activity?> GetActivityAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Activities.SingleOrDefault(a => a.Id == id));

        public void Add(Activity activity) => Activities.Add(activity);

        public Task<IReadOnlyList<Ticket>> ListTicketsAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Ticket>>(Tickets.Where(t =>
                (accountId == null || t.AccountId == accountId) && (!openOnly || t.Status is TicketStatus.Open or TicketStatus.InProgress)).ToList());

        public Task<Ticket?> GetTicketAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Tickets.SingleOrDefault(t => t.Id == id));

        public void Add(Ticket ticket) => Tickets.Add(ticket);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters);
            var sizes = (Accounts.Count, Contacts.Count, Leads.Count, Opportunities.Count, Tickets.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                counters.Clear();
                foreach (var (k, v) in saved)
                {
                    counters[k] = v;
                }

                Accounts.RemoveRange(sizes.Item1, Accounts.Count - sizes.Item1);
                Contacts.RemoveRange(sizes.Item2, Contacts.Count - sizes.Item2);
                Leads.RemoveRange(sizes.Item3, Leads.Count - sizes.Item3);
                Opportunities.RemoveRange(sizes.Item4, Opportunities.Count - sizes.Item4);
                Tickets.RemoveRange(sizes.Item5, Tickets.Count - sizes.Item5);
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken) =>
            Task.FromResult(counters[series] = counters.GetValueOrDefault(series) + 1);

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2027, 4, 10, 9, 0, 0, TimeSpan.Zero);

        public DateTimeOffset UtcNow => Now;
    }

    private sealed class Options : IOptionsMonitor<CrmOptions>
    {
        public CrmOptions CurrentValue { get; } = new();

        public CrmOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<CrmOptions, string?> listener) => null;
    }
}
