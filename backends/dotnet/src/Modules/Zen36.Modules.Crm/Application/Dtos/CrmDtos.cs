using Zen36.Modules.Crm.Domain;

namespace Zen36.Modules.Crm.Application.Dtos;

/// <summary>What the forms offer: the people who can sign in (empty with an outside sign-in provider) and the usual currency.</summary>
public sealed record CrmChoicesDto(IReadOnlyList<CrmPersonDto> People, string CurrencyCode);

public sealed record CrmPersonDto(string Code, string Name);

/// <summary>Also replaces the details of an existing account.</summary>
public sealed record CreateAccountRequest(string Name, string? Industry, string? Email, string? Phone, string? Website, string? Owner, string? CustomerCode);

public sealed record AccountDto(
    Guid Id, string Name, string? Industry, string? Email, string? Phone, string? Website, string? Owner, string? CustomerCode, string CreatedBy, DateTimeOffset CreatedAt);

public sealed record CreateContactRequest(Guid? AccountId, string FullName, string? JobTitle, string? Email, string? Phone);

public sealed record UpdateContactRequest(string FullName, string? JobTitle, string? Email, string? Phone);

public sealed record ContactDto(Guid Id, Guid? AccountId, string FullName, string? JobTitle, string? Email, string? Phone);

/// <summary>Also replaces the details of an open lead.</summary>
public sealed record CreateLeadRequest(string FullName, string? Company, string? Email, string? Phone, string? Source, string? Owner, decimal? EstimatedValue);

public sealed record DisqualifyLeadRequest(string Reason);

/// <summary>
/// AccountId null: a new account is made from the lead's company (or name). OpportunityTitle null: no opportunity.
/// Amount defaults to the lead's estimated value.
/// </summary>
public sealed record ConvertLeadRequest(Guid? AccountId, string? OpportunityTitle, decimal? Amount, string? CurrencyCode, DateOnly? ExpectedClose);

public sealed record LeadDto(
    Guid Id, string Number, string FullName, string? Company, string? Email, string? Phone, string? Source, string? Owner, decimal? EstimatedValue,
    LeadStatus Status, string? DisqualifyReason, Guid? AccountId, Guid? ContactId, Guid? OpportunityId, DateTimeOffset CreatedAt);

public sealed record CreateOpportunityRequest(
    Guid AccountId, string Title, decimal Amount, string CurrencyCode, OpportunityStage Stage, int? Probability, DateOnly? ExpectedClose, string? Owner);

/// <summary>Probability null: the usual one of its stage.</summary>
public sealed record UpdateOpportunityRequest(string Title, decimal Amount, string CurrencyCode, int? Probability, DateOnly? ExpectedClose, string? Owner);

public sealed record MoveStageRequest(OpportunityStage Stage, int? Probability, string? Note);

public sealed record WinOpportunityRequest(string? Note);

public sealed record LoseOpportunityRequest(string Reason);

public sealed record StageChangeDto(OpportunityStage FromStage, OpportunityStage ToStage, DateOnly ChangedOn, string? Note, string CreatedBy);

public sealed record OpportunityDto(
    Guid Id, string Number, Guid AccountId, string AccountName, string Title, decimal Amount, string CurrencyCode, OpportunityStage Stage, int Probability, decimal WeightedAmount,
    DateOnly? ExpectedClose, string? Owner, DateOnly? ClosedOn, string? LostReason, IReadOnlyList<StageChangeDto> History);

public sealed record PipelineRowDto(OpportunityStage Stage, string CurrencyCode, int Count, decimal Amount, decimal WeightedAmount);

public sealed record CreateActivityRequest(
    ActivityKind Kind, string Subject, string? Notes, DateOnly? DueOn, string? AssignedTo, Guid? LeadId, Guid? AccountId, Guid? OpportunityId);

public sealed record UpdateActivityRequest(string Subject, string? Notes, DateOnly? DueOn, string? AssignedTo);

public sealed record CompleteActivityRequest(DateOnly? DoneOn, string? Outcome);

/// <summary>About: the name of the lead, account or opportunity.</summary>
public sealed record ActivityDto(
    Guid Id, ActivityKind Kind, string Subject, string? Notes, DateOnly? DueOn, string? AssignedTo, Guid? LeadId, Guid? AccountId, Guid? OpportunityId,
    DateOnly? DoneOn, string? Outcome, bool Overdue, string About);

public sealed record CreateTicketRequest(
    Guid? AccountId, Guid? ContactId, string Subject, string? Description, string? Category, TicketPriority Priority, string? AssignedTo);

public sealed record AssignTicketRequest(string AssignedTo);

public sealed record TicketCommentRequest(string Body, bool IsInternal);

public sealed record ResolveTicketRequest(string Resolution);

public sealed record ReopenTicketRequest(string Reason);

public sealed record TicketCommentDto(string Body, bool IsInternal, DateTimeOffset WrittenAt, string CreatedBy);

public sealed record TicketDto(
    Guid Id, string Number, Guid? AccountId, string? AccountName, Guid? ContactId, string? ContactName, string Subject, string? Description, string? Category,
    TicketPriority Priority, TicketStatus Status,
    string? AssignedTo, DateTimeOffset OpenedAt, DateTimeOffset DueAt, DateTimeOffset? ResolvedAt, string? Resolution, bool Overdue,
    IReadOnlyList<TicketCommentDto> Comments);

internal static class CrmMappings
{
    private static string? Name(IReadOnlyDictionary<Guid, string> names, Guid? id) => id is { } i ? names.GetValueOrDefault(i) : null;

    public static AccountDto ToDto(this CrmAccount a) => new(a.Id, a.Name, a.Industry, a.Email, a.Phone, a.Website, a.Owner, a.CustomerCode, a.CreatedBy, a.CreatedAt);

    public static ContactDto ToDto(this Contact c) => new(c.Id, c.AccountId, c.FullName, c.JobTitle, c.Email, c.Phone);

    public static LeadDto ToDto(this Lead l) => new(
        l.Id, l.Number, l.FullName, l.Company, l.Email, l.Phone, l.Source, l.Owner, l.EstimatedValue, l.Status, l.DisqualifyReason, l.AccountId, l.ContactId,
        l.OpportunityId, l.CreatedAt);

    public static OpportunityDto ToDto(this Opportunity o, IReadOnlyDictionary<Guid, string> names) => new(
        o.Id, o.Number, o.AccountId, names.GetValueOrDefault(o.AccountId, string.Empty), o.Title, o.Amount, o.CurrencyCode, o.Stage, o.Probability, o.WeightedAmount, o.ExpectedClose, o.Owner, o.ClosedOn, o.LostReason,
        o.History.OrderBy(h => h.CreatedAt).Select(h => new StageChangeDto(h.FromStage, h.ToStage, h.ChangedOn, h.Note, h.CreatedBy)).ToList());

    public static ActivityDto ToDto(this Activity a, DateOnly today, IReadOnlyDictionary<Guid, string> names) => new(
        a.Id, a.Kind, a.Subject, a.Notes, a.DueOn, a.AssignedTo, a.LeadId, a.AccountId, a.OpportunityId, a.DoneOn, a.Outcome, a.DoneOn is null && a.DueOn < today,
        names.GetValueOrDefault(a.AboutId, string.Empty));

    public static TicketDto ToDto(this Ticket t, DateTimeOffset now, IReadOnlyDictionary<Guid, string> names) => new(
        t.Id, t.Number, t.AccountId, Name(names, t.AccountId), t.ContactId, Name(names, t.ContactId), t.Subject, t.Description, t.Category, t.Priority, t.Status, t.AssignedTo, t.OpenedAt, t.DueAt, t.ResolvedAt,
        t.Resolution, t.IsOverdue(now), t.Comments.OrderBy(c => c.WrittenAt).Select(c => new TicketCommentDto(c.Body, c.IsInternal, c.WrittenAt, c.CreatedBy)).ToList());
}
