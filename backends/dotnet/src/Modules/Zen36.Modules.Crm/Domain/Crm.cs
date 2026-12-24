using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Crm.Domain;

public static class CrmErrors
{
    public static readonly Error TextInvalid = Error.Validation(
        "crm.text_invalid", "Names and subjects 1 to 200 characters; e-mail 254, phone 30, codes and sources 50; notes max 2000.");

    public static readonly Error EmailInvalid = Error.Validation("crm.email_invalid", "E-mail address is not valid.");

    public static readonly Error AmountInvalid = Error.Validation("crm.amount_invalid", "Amounts are 0 or more with at most 2 decimals and a 3-letter currency.");

    public static readonly Error ProbabilityInvalid = Error.Validation("crm.probability_invalid", "Probability is 0 to 100.");

    public static readonly Error ActivityTargetRequired = Error.Validation("crm.activity_target_required", "An activity is for exactly one lead, account or opportunity.");

    public static Error AccountNotFound(Guid id) => Error.NotFound("crm.account_not_found", $"Account {id} was not found.");

    public static Error ContactNotFound(Guid id) => Error.NotFound("crm.contact_not_found", $"Contact {id} was not found.");

    public static Error LeadNotFound(Guid id) => Error.NotFound("crm.lead_not_found", $"Lead {id} was not found.");

    public static Error OpportunityNotFound(Guid id) => Error.NotFound("crm.opportunity_not_found", $"Opportunity {id} was not found.");

    public static Error ActivityNotFound(Guid id) => Error.NotFound("crm.activity_not_found", $"Activity {id} was not found.");

    public static Error TicketNotFound(Guid id) => Error.NotFound("crm.ticket_not_found", $"Ticket {id} was not found.");

    public static readonly Error ContactOfOther = Error.Validation("crm.contact_of_other", "The contact belongs to another account.");

    public static readonly Error DoneInFuture = Error.Validation("crm.done_in_future", "The day it was done cannot be in the future.");

    public static Error AccountNameTaken(string name) => Error.Conflict("crm.account_name_taken", $"An account named {name} already exists.");

    public static Error LeadClosed(string number) => Error.Rule("crm.lead_closed", $"Lead {number} is already converted or disqualified.");

    public static Error OpportunityClosed(string number) => Error.Rule("crm.opportunity_closed", $"Opportunity {number} is already won or lost.");

    public static Error StageInvalid(string number) => Error.Rule("crm.stage_invalid", $"Opportunity {number}: use win/lose to close; the stage must change.");

    public static Error ActivityDone => Error.Rule("crm.activity_done", "The activity is already done.");

    public static Error TicketStatusInvalid(string number, TicketStatus from, TicketStatus to) =>
        Error.Rule("crm.ticket_status_invalid", $"Ticket {number}: cannot move from {from} to {to}.");

    internal static string? Clean(string? value, int max, out bool ok)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        ok = trimmed is null || trimmed.Length <= max;
        return trimmed;
    }

    internal static bool Required(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    /// <summary>Light check only (one @, a dot after it, no spaces); real proof is a bounce-free send.</summary>
    internal static bool EmailOk(string? email) =>
        email is null || (email.Length <= 254 && !email.Contains(' ') && email.IndexOf('@') is var at && at > 0 && at == email.LastIndexOf('@') && email.IndexOf('.', at) > at + 1 && !email.EndsWith('.'));

    internal static bool AmountOk(decimal? amount) => amount is null || (amount >= 0 && decimal.Round(amount.Value, 2) == amount);
}

/// <summary>A company or person we sell to or serve. CustomerCode links to the AR customer once one exists.</summary>
public sealed class CrmAccount : AuditableEntity
{
    private CrmAccount() { } // EF Core

    public string Name { get; private set; } = string.Empty;

    public string? Industry { get; private set; }

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public string? Website { get; private set; }

    public string? Owner { get; private set; }

    public string? CustomerCode { get; private set; }

    public static Result<CrmAccount> Create(string name, string? industry, string? email, string? phone, string? website, string? owner, string? customerCode)
    {
        var account = new CrmAccount();
        var done = account.Change(name, industry, email, phone, website, owner, customerCode);
        return done.IsSuccess ? account : done.Error;
    }

    public Result Change(string name, string? industry, string? email, string? phone, string? website, string? owner, string? customerCode)
    {
        var ind = CrmErrors.Clean(industry, 50, out var a);
        var mail = CrmErrors.Clean(email, 254, out var b);
        var tel = CrmErrors.Clean(phone, 30, out var c);
        var web = CrmErrors.Clean(website, 200, out var d);
        var own = CrmErrors.Clean(owner, 100, out var e);
        var code = CrmErrors.Clean(customerCode, 50, out var f);
        if (!CrmErrors.Required(name, 200) || !(a && b && c && d && e && f))
        {
            return CrmErrors.TextInvalid;
        }

        if (!CrmErrors.EmailOk(mail))
        {
            return CrmErrors.EmailInvalid;
        }

        (Name, Industry, Email, Phone, Website, Owner, CustomerCode) = (name.Trim(), ind, mail?.ToLowerInvariant(), tel, web, own, code?.ToUpperInvariant());
        return Result.Success();
    }
}

public sealed class Contact : AuditableEntity
{
    private Contact() { } // EF Core

    public Guid? AccountId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string? JobTitle { get; private set; }

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public static Result<Contact> Create(Guid? accountId, string fullName, string? jobTitle, string? email, string? phone)
    {
        var contact = new Contact { AccountId = accountId };
        var done = contact.Change(fullName, jobTitle, email, phone);
        return done.IsSuccess ? contact : done.Error;
    }

    public Result Change(string fullName, string? jobTitle, string? email, string? phone)
    {
        var job = CrmErrors.Clean(jobTitle, 100, out var a);
        var mail = CrmErrors.Clean(email, 254, out var b);
        var tel = CrmErrors.Clean(phone, 30, out var c);
        if (!CrmErrors.Required(fullName, 200) || !(a && b && c))
        {
            return CrmErrors.TextInvalid;
        }

        if (!CrmErrors.EmailOk(mail))
        {
            return CrmErrors.EmailInvalid;
        }

        (FullName, JobTitle, Email, Phone) = (fullName.Trim(), job, mail?.ToLowerInvariant(), tel);
        return Result.Success();
    }
}

public enum LeadStatus
{
    New,
    Qualified,
    Disqualified,
    Converted,
}

public sealed class Lead : AuditableEntity
{
    private Lead() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string? Company { get; private set; }

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public string? Source { get; private set; }

    public string? Owner { get; private set; }

    public decimal? EstimatedValue { get; private set; }

    public LeadStatus Status { get; private set; }

    public string? DisqualifyReason { get; private set; }

    public Guid? AccountId { get; private set; }

    public Guid? ContactId { get; private set; }

    public Guid? OpportunityId { get; private set; }

    public bool IsClosed => Status is LeadStatus.Converted or LeadStatus.Disqualified;

    public static Result<Lead> Create(string number, string fullName, string? company, string? email, string? phone, string? source, string? owner, decimal? estimatedValue)
    {
        var lead = new Lead { Number = number, Status = LeadStatus.New };
        var done = lead.Change(fullName, company, email, phone, source, owner, estimatedValue);
        return done.IsSuccess ? lead : done.Error;
    }

    public Result Change(string fullName, string? company, string? email, string? phone, string? source, string? owner, decimal? estimatedValue)
    {
        if (IsClosed)
        {
            return CrmErrors.LeadClosed(Number);
        }

        var co = CrmErrors.Clean(company, 200, out var a);
        var mail = CrmErrors.Clean(email, 254, out var b);
        var tel = CrmErrors.Clean(phone, 30, out var c);
        var src = CrmErrors.Clean(source, 50, out var d);
        var own = CrmErrors.Clean(owner, 100, out var e);
        if (!CrmErrors.Required(fullName, 200) || !(a && b && c && d && e))
        {
            return CrmErrors.TextInvalid;
        }

        if (!CrmErrors.EmailOk(mail))
        {
            return CrmErrors.EmailInvalid;
        }

        if (!CrmErrors.AmountOk(estimatedValue))
        {
            return CrmErrors.AmountInvalid;
        }

        (FullName, Company, Email, Phone, Source, Owner, EstimatedValue) = (fullName.Trim(), co, mail?.ToLowerInvariant(), tel, src, own, estimatedValue);
        return Result.Success();
    }

    public Result Qualify()
    {
        if (IsClosed)
        {
            return CrmErrors.LeadClosed(Number);
        }

        Status = LeadStatus.Qualified;
        return Result.Success();
    }

    public Result Disqualify(string reason)
    {
        if (IsClosed)
        {
            return CrmErrors.LeadClosed(Number);
        }

        if (!CrmErrors.Required(reason, 500))
        {
            return CrmErrors.TextInvalid;
        }

        Status = LeadStatus.Disqualified;
        DisqualifyReason = reason.Trim();
        return Result.Success();
    }

    public Result MarkConverted(Guid accountId, Guid contactId, Guid? opportunityId)
    {
        if (IsClosed)
        {
            return CrmErrors.LeadClosed(Number);
        }

        Status = LeadStatus.Converted;
        AccountId = accountId;
        ContactId = contactId;
        OpportunityId = opportunityId;
        return Result.Success();
    }
}

public enum OpportunityStage
{
    Prospecting,
    Qualification,
    Proposal,
    Negotiation,
    Won,
    Lost,
}

public sealed class Opportunity : AuditableEntity
{
    private readonly List<OpportunityStageChange> _history = [];

    private Opportunity() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid AccountId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public OpportunityStage Stage { get; private set; }

    /// <summary>Win chance 0..100; defaults per stage, can be overridden.</summary>
    public int Probability { get; private set; }

    public DateOnly? ExpectedClose { get; private set; }

    public string? Owner { get; private set; }

    public DateOnly? ClosedOn { get; private set; }

    public string? LostReason { get; private set; }

    public bool IsClosed => Stage is OpportunityStage.Won or OpportunityStage.Lost;

    public decimal WeightedAmount => decimal.Round(Amount * Probability / 100m, 2);

    public IReadOnlyList<OpportunityStageChange> History => _history;

    public static int DefaultProbability(OpportunityStage stage) => stage switch
    {
        OpportunityStage.Prospecting => 10,
        OpportunityStage.Qualification => 25,
        OpportunityStage.Proposal => 50,
        OpportunityStage.Negotiation => 75,
        OpportunityStage.Won => 100,
        _ => 0,
    };

    public static Result<Opportunity> Create(
        string number, Guid accountId, string title, decimal amount, string currencyCode, OpportunityStage stage, int? probability, DateOnly? expectedClose, string? owner)
    {
        if (stage is OpportunityStage.Won or OpportunityStage.Lost)
        {
            return CrmErrors.StageInvalid(number);
        }

        var opportunity = new Opportunity { Number = number, AccountId = accountId, Stage = stage };
        var done = opportunity.Change(title, amount, currencyCode, probability, expectedClose, owner);
        return done.IsSuccess ? opportunity : done.Error;
    }

    /// <summary>Everything but the account and the stage. No probability = the usual one of the stage.</summary>
    public Result Change(string title, decimal amount, string currencyCode, int? probability, DateOnly? expectedClose, string? owner)
    {
        if (IsClosed)
        {
            return CrmErrors.OpportunityClosed(Number);
        }

        var own = CrmErrors.Clean(owner, 100, out var ok);
        if (!CrmErrors.Required(title, 200) || !ok)
        {
            return CrmErrors.TextInvalid;
        }

        if (!CrmErrors.AmountOk(amount) || currencyCode?.Trim().Length != 3)
        {
            return CrmErrors.AmountInvalid;
        }

        if (probability is < 0 or > 100)
        {
            return CrmErrors.ProbabilityInvalid;
        }

        (Title, Amount, CurrencyCode, Probability, ExpectedClose, Owner) =
            (title.Trim(), amount, currencyCode.Trim().ToUpperInvariant(), probability ?? DefaultProbability(Stage), expectedClose, own);
        return Result.Success();
    }

    public Result MoveTo(OpportunityStage stage, int? probability, DateOnly today, string? note)
    {
        if (IsClosed)
        {
            return CrmErrors.OpportunityClosed(Number);
        }

        if (stage is OpportunityStage.Won or OpportunityStage.Lost || stage == Stage)
        {
            return CrmErrors.StageInvalid(Number);
        }

        if (probability is < 0 or > 100)
        {
            return CrmErrors.ProbabilityInvalid;
        }

        return Change(stage, probability ?? DefaultProbability(stage), today, note);
    }

    public Result Win(DateOnly today, string? note) => IsClosed ? CrmErrors.OpportunityClosed(Number) : Change(OpportunityStage.Won, 100, today, note);

    public Result Lose(DateOnly today, string reason)
    {
        if (IsClosed)
        {
            return CrmErrors.OpportunityClosed(Number);
        }

        if (!CrmErrors.Required(reason, 500))
        {
            return CrmErrors.TextInvalid;
        }

        LostReason = reason.Trim();
        return Change(OpportunityStage.Lost, 0, today, reason);
    }

    private Result Change(OpportunityStage stage, int probability, DateOnly today, string? note)
    {
        var text = CrmErrors.Clean(note, 500, out var ok);
        if (!ok)
        {
            return CrmErrors.TextInvalid;
        }

        _history.Add(new OpportunityStageChange(Id, Stage, stage, today, text));
        Stage = stage;
        Probability = probability;
        if (IsClosed)
        {
            ClosedOn = today;
        }

        return Result.Success();
    }
}

public sealed class OpportunityStageChange : AuditableEntity
{
    private OpportunityStageChange() { } // EF Core

    internal OpportunityStageChange(Guid opportunityId, OpportunityStage from, OpportunityStage to, DateOnly on, string? note)
    {
        OpportunityId = opportunityId;
        FromStage = from;
        ToStage = to;
        ChangedOn = on;
        Note = note;
    }

    public Guid OpportunityId { get; private set; }

    public OpportunityStage FromStage { get; private set; }

    public OpportunityStage ToStage { get; private set; }

    public DateOnly ChangedOn { get; private set; }

    public string? Note { get; private set; }
}

public enum ActivityKind
{
    Call,
    Meeting,
    Email,
    Task,
    Note,
}

/// <summary>A call, meeting, e-mail, task or note on exactly one lead, account or opportunity.</summary>
public sealed class Activity : AuditableEntity
{
    private Activity() { } // EF Core

    public ActivityKind Kind { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public string? Notes { get; private set; }

    public DateOnly? DueOn { get; private set; }

    public string? AssignedTo { get; private set; }

    public Guid? LeadId { get; private set; }

    public Guid? AccountId { get; private set; }

    public Guid? OpportunityId { get; private set; }

    /// <summary>The one record it is about.</summary>
    public Guid AboutId => (LeadId ?? AccountId ?? OpportunityId)!.Value;

    public DateOnly? DoneOn { get; private set; }

    public string? Outcome { get; private set; }

    public static Result<Activity> Create(
        ActivityKind kind, string subject, string? notes, DateOnly? dueOn, string? assignedTo, Guid? leadId, Guid? accountId, Guid? opportunityId, DateOnly today)
    {
        if (new[] { leadId, accountId, opportunityId }.Count(x => x is not null) != 1)
        {
            return CrmErrors.ActivityTargetRequired;
        }

        // A note is a record of something that happened: done on creation.
        var activity = new Activity { Kind = kind, LeadId = leadId, AccountId = accountId, OpportunityId = opportunityId };
        var done = activity.Change(subject, notes, dueOn, assignedTo);
        if (done.IsFailure)
        {
            return done.Error;
        }

        activity.DoneOn = kind == ActivityKind.Note ? today : null;
        return activity;
    }

    public Result Change(string subject, string? notes, DateOnly? dueOn, string? assignedTo)
    {
        if (DoneOn is not null)
        {
            return CrmErrors.ActivityDone;
        }

        var text = CrmErrors.Clean(notes, 2000, out var a);
        var who = CrmErrors.Clean(assignedTo, 100, out var b);
        if (!CrmErrors.Required(subject, 200) || !(a && b))
        {
            return CrmErrors.TextInvalid;
        }

        (Subject, Notes, DueOn, AssignedTo) = (subject.Trim(), text, dueOn, who);
        return Result.Success();
    }

    public Result Complete(DateOnly on, string? outcome)
    {
        if (DoneOn is not null)
        {
            return CrmErrors.ActivityDone;
        }

        var text = CrmErrors.Clean(outcome, 1000, out var ok);
        if (!ok)
        {
            return CrmErrors.TextInvalid;
        }

        DoneOn = on;
        Outcome = text;
        return Result.Success();
    }
}

public enum TicketPriority
{
    Low,
    Normal,
    High,
    Urgent,
}

public enum TicketStatus
{
    Open,
    InProgress,
    Resolved,
    Closed,
}

/// <summary>Customer service request. Resolve-by time comes from the priority (Crm:TicketResolveHours).</summary>
public sealed class Ticket : AuditableEntity
{
    private readonly List<TicketComment> _comments = [];

    private Ticket() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid? AccountId { get; private set; }

    public Guid? ContactId { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string? Category { get; private set; }

    public TicketPriority Priority { get; private set; }

    public TicketStatus Status { get; private set; }

    public string? AssignedTo { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public string? Resolution { get; private set; }

    public IReadOnlyList<TicketComment> Comments => _comments;

    public bool IsOverdue(DateTimeOffset now) => (ResolvedAt ?? now) > DueAt;

    public static Result<Ticket> Create(
        string number, Guid? accountId, Guid? contactId, string subject, string? description, string? category, TicketPriority priority, string? assignedTo,
        DateTimeOffset now, int resolveHours)
    {
        var text = CrmErrors.Clean(description, 2000, out var a);
        var cat = CrmErrors.Clean(category, 50, out var b);
        var who = CrmErrors.Clean(assignedTo, 100, out var c);
        if (!CrmErrors.Required(subject, 200) || !(a && b && c))
        {
            return CrmErrors.TextInvalid;
        }

        return new Ticket
        {
            Number = number, AccountId = accountId, ContactId = contactId, Subject = subject.Trim(), Description = text, Category = cat, Priority = priority,
            Status = who is null ? TicketStatus.Open : TicketStatus.InProgress, AssignedTo = who, OpenedAt = now, DueAt = now.AddHours(resolveHours),
        };
    }

    public Result Assign(string assignee)
    {
        if (Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return CrmErrors.TicketStatusInvalid(Number, Status, TicketStatus.InProgress);
        }

        if (!CrmErrors.Required(assignee, 100))
        {
            return CrmErrors.TextInvalid;
        }

        AssignedTo = assignee.Trim();
        Status = TicketStatus.InProgress;
        return Result.Success();
    }

    public Result AddComment(string body, bool isInternal, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return CrmErrors.TicketStatusInvalid(Number, Status, Status);
        }

        if (!CrmErrors.Required(body, 2000))
        {
            return CrmErrors.TextInvalid;
        }

        _comments.Add(new TicketComment(Id, body.Trim(), isInternal, now));
        return Result.Success();
    }

    public Result Resolve(string resolution, DateTimeOffset now)
    {
        if (Status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return CrmErrors.TicketStatusInvalid(Number, Status, TicketStatus.Resolved);
        }

        if (!CrmErrors.Required(resolution, 1000))
        {
            return CrmErrors.TextInvalid;
        }

        Status = TicketStatus.Resolved;
        Resolution = resolution.Trim();
        ResolvedAt = now;
        return Result.Success();
    }

    /// <summary>Customer says it is not fixed: back to work, the resolve-by time stays.</summary>
    public Result Reopen(string reason, DateTimeOffset now)
    {
        if (Status != TicketStatus.Resolved)
        {
            return CrmErrors.TicketStatusInvalid(Number, Status, TicketStatus.InProgress);
        }

        if (!CrmErrors.Required(reason, 2000))
        {
            return CrmErrors.TextInvalid;
        }

        Status = AssignedTo is null ? TicketStatus.Open : TicketStatus.InProgress;
        ResolvedAt = null;
        Resolution = null;
        _comments.Add(new TicketComment(Id, "Reopened: " + reason.Trim(), false, now));
        return Result.Success();
    }

    public Result Close()
    {
        if (Status != TicketStatus.Resolved)
        {
            return CrmErrors.TicketStatusInvalid(Number, Status, TicketStatus.Closed);
        }

        Status = TicketStatus.Closed;
        return Result.Success();
    }
}

public sealed class TicketComment : AuditableEntity
{
    private TicketComment() { } // EF Core

    internal TicketComment(Guid ticketId, string body, bool isInternal, DateTimeOffset at)
    {
        TicketId = ticketId;
        Body = body;
        IsInternal = isInternal;
        WrittenAt = at;
    }

    public Guid TicketId { get; private set; }

    public string Body { get; private set; } = string.Empty;

    /// <summary>Staff-only note, not shown to the customer.</summary>
    public bool IsInternal { get; private set; }

    public DateTimeOffset WrittenAt { get; private set; }
}
