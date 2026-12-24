using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Crm.Application.Dtos;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Crm.Api.Controllers;

public abstract class CrmControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>What the forms offer, for users who may not see the user list.</summary>
[Route("crm/choices")]
public sealed class CrmChoicesController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<CrmChoicesDto>> Get(CancellationToken cancellationToken) => Ok(await crm.ChoicesAsync(cancellationToken));
}

[Route("crm/accounts")]
public sealed class CrmAccountsController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> List([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await crm.ListAccountsAsync(search, cancellationToken));

    [RequirePermission("crm.accounts.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetAccountAsync(id, cancellationToken));

    [RequirePermission("crm.accounts.manage")]

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create(CreateAccountRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateAccountAsync(request, cancellationToken));

    [RequirePermission("crm.accounts.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AccountDto>> Update(Guid id, CreateAccountRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.UpdateAccountAsync(id, request, cancellationToken));
}

[Route("crm/contacts")]
public sealed class ContactsController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ContactDto>>> List([FromQuery] Guid? accountId, CancellationToken cancellationToken) =>
        Ok(await crm.ListContactsAsync(accountId, cancellationToken));

    [RequirePermission("crm.accounts.manage")]

    [HttpPost]
    public async Task<ActionResult<ContactDto>> Create(CreateContactRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateContactAsync(request, cancellationToken));

    [RequirePermission("crm.accounts.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ContactDto>> Update(Guid id, UpdateContactRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.UpdateContactAsync(id, request, cancellationToken));
}

[Route("crm/leads")]
public sealed class LeadsController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeadDto>>> List([FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListLeadsAsync(openOnly, cancellationToken));

    [RequirePermission("crm.accounts.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LeadDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetLeadAsync(id, cancellationToken));

    [RequirePermission("crm.leads.manage")]

    [HttpPost]
    public async Task<ActionResult<LeadDto>> Create(CreateLeadRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateLeadAsync(request, cancellationToken));

    [RequirePermission("crm.leads.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LeadDto>> Update(Guid id, CreateLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.UpdateLeadAsync(id, request, cancellationToken));

    [RequirePermission("crm.leads.manage")]

    [HttpPost("{id:guid}/qualify")]
    public async Task<ActionResult<LeadDto>> Qualify(Guid id, CancellationToken cancellationToken) => Respond(await crm.QualifyLeadAsync(id, cancellationToken));

    [RequirePermission("crm.leads.manage")]

    [HttpPost("{id:guid}/disqualify")]
    public async Task<ActionResult<LeadDto>> Disqualify(Guid id, DisqualifyLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.DisqualifyLeadAsync(id, request, cancellationToken));

    /// <summary>Make (or reuse) the account, add the contact and optionally an opportunity, in one transaction.</summary>
    [RequirePermission("crm.leads.manage")]
    [HttpPost("{id:guid}/convert")]
    public async Task<ActionResult<LeadDto>> Convert(Guid id, ConvertLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ConvertLeadAsync(id, request, cancellationToken));
}

[Route("crm/opportunities")]
public sealed class OpportunitiesController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpportunityDto>>> List([FromQuery] Guid? accountId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListOpportunitiesAsync(accountId, openOnly, cancellationToken));

    [RequirePermission("crm.accounts.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OpportunityDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetOpportunityAsync(id, cancellationToken));

    [RequirePermission("crm.opportunities.manage")]

    [HttpPost]
    public async Task<ActionResult<OpportunityDto>> Create(CreateOpportunityRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateOpportunityAsync(request, cancellationToken));

    [RequirePermission("crm.opportunities.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OpportunityDto>> Update(Guid id, UpdateOpportunityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.UpdateOpportunityAsync(id, request, cancellationToken));

    [RequirePermission("crm.opportunities.manage")]

    [HttpPost("{id:guid}/stage")]
    public async Task<ActionResult<OpportunityDto>> Stage(Guid id, MoveStageRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.MoveStageAsync(id, request, cancellationToken));

    [RequirePermission("crm.opportunities.manage")]

    [HttpPost("{id:guid}/win")]
    public async Task<ActionResult<OpportunityDto>> Win(Guid id, WinOpportunityRequest? request, CancellationToken cancellationToken) =>
        Respond(await crm.WinAsync(id, request, cancellationToken));

    [RequirePermission("crm.opportunities.manage")]

    [HttpPost("{id:guid}/lose")]
    public async Task<ActionResult<OpportunityDto>> Lose(Guid id, LoseOpportunityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.LoseAsync(id, request, cancellationToken));

    /// <summary>Open opportunities by stage and currency: count, amount, probability-weighted amount.</summary>
    [RequirePermission("crm.accounts.view")]
    [HttpGet("pipeline")]
    public async Task<ActionResult<IReadOnlyList<PipelineRowDto>>> Pipeline(CancellationToken cancellationToken) => Ok(await crm.PipelineAsync(cancellationToken));
}

[Route("crm/activities")]
public sealed class ActivitiesController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ActivityDto>>> List(
        [FromQuery] Guid? leadId, [FromQuery] Guid? accountId, [FromQuery] Guid? opportunityId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListActivitiesAsync(leadId, accountId, opportunityId, openOnly, cancellationToken));

    [RequirePermission("crm.activities.manage")]

    [HttpPost]
    public async Task<ActionResult<ActivityDto>> Create(CreateActivityRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateActivityAsync(request, cancellationToken));

    [RequirePermission("crm.activities.manage")]

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ActivityDto>> Update(Guid id, UpdateActivityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.UpdateActivityAsync(id, request, cancellationToken));

    [RequirePermission("crm.activities.manage")]

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ActivityDto>> Complete(Guid id, CompleteActivityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.CompleteActivityAsync(id, request, cancellationToken));
}

[Route("crm/tickets")]
public sealed class TicketsController(ICrmService crm) : CrmControllerBase
{
    [RequirePermission("crm.accounts.view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> List([FromQuery] Guid? accountId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListTicketsAsync(accountId, openOnly, cancellationToken));

    [RequirePermission("crm.accounts.view")]

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetTicketAsync(id, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost]
    public async Task<ActionResult<TicketDto>> Create(CreateTicketRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateTicketAsync(request, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost("{id:guid}/assign")]
    public async Task<ActionResult<TicketDto>> Assign(Guid id, AssignTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.AssignTicketAsync(id, request, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<TicketDto>> Comment(Guid id, TicketCommentRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.CommentTicketAsync(id, request, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost("{id:guid}/resolve")]
    public async Task<ActionResult<TicketDto>> Resolve(Guid id, ResolveTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ResolveTicketAsync(id, request, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<TicketDto>> Reopen(Guid id, ReopenTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ReopenTicketAsync(id, request, cancellationToken));

    [RequirePermission("crm.tickets.manage")]

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<TicketDto>> Close(Guid id, CancellationToken cancellationToken) => Respond(await crm.CloseTicketAsync(id, cancellationToken));
}
