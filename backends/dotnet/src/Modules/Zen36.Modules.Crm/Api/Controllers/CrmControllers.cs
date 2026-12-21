using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Modules.Crm.Application.Dtos;
using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.SharedKernel;

namespace Zen36.Modules.Crm.Api.Controllers;

public abstract class CrmControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

[Route("crm/accounts")]
public sealed class CrmAccountsController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AccountDto>>> List([FromQuery] string? search, CancellationToken cancellationToken) =>
        Ok(await crm.ListAccountsAsync(search, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetAccountAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create(CreateAccountRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateAccountAsync(request, cancellationToken));
}

[Route("crm/contacts")]
public sealed class ContactsController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ContactDto>>> List([FromQuery] Guid? accountId, CancellationToken cancellationToken) =>
        Ok(await crm.ListContactsAsync(accountId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ContactDto>> Create(CreateContactRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateContactAsync(request, cancellationToken));
}

[Route("crm/leads")]
public sealed class LeadsController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeadDto>>> List([FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListLeadsAsync(openOnly, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LeadDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetLeadAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<LeadDto>> Create(CreateLeadRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateLeadAsync(request, cancellationToken));

    [HttpPost("{id:guid}/qualify")]
    public async Task<ActionResult<LeadDto>> Qualify(Guid id, CancellationToken cancellationToken) => Respond(await crm.QualifyLeadAsync(id, cancellationToken));

    [HttpPost("{id:guid}/disqualify")]
    public async Task<ActionResult<LeadDto>> Disqualify(Guid id, DisqualifyLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.DisqualifyLeadAsync(id, request, cancellationToken));

    /// <summary>Make (or reuse) the account, add the contact and optionally an opportunity, in one transaction.</summary>
    [HttpPost("{id:guid}/convert")]
    public async Task<ActionResult<LeadDto>> Convert(Guid id, ConvertLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ConvertLeadAsync(id, request, cancellationToken));
}

[Route("crm/opportunities")]
public sealed class OpportunitiesController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OpportunityDto>>> List([FromQuery] Guid? accountId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListOpportunitiesAsync(accountId, openOnly, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OpportunityDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetOpportunityAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<OpportunityDto>> Create(CreateOpportunityRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateOpportunityAsync(request, cancellationToken));

    [HttpPost("{id:guid}/stage")]
    public async Task<ActionResult<OpportunityDto>> Stage(Guid id, MoveStageRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.MoveStageAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/win")]
    public async Task<ActionResult<OpportunityDto>> Win(Guid id, WinOpportunityRequest? request, CancellationToken cancellationToken) =>
        Respond(await crm.WinAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/lose")]
    public async Task<ActionResult<OpportunityDto>> Lose(Guid id, LoseOpportunityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.LoseAsync(id, request, cancellationToken));

    /// <summary>Open opportunities by stage and currency: count, amount, probability-weighted amount.</summary>
    [HttpGet("pipeline")]
    public async Task<ActionResult<IReadOnlyList<PipelineRowDto>>> Pipeline(CancellationToken cancellationToken) => Ok(await crm.PipelineAsync(cancellationToken));
}

[Route("crm/activities")]
public sealed class ActivitiesController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ActivityDto>>> List(
        [FromQuery] Guid? leadId, [FromQuery] Guid? accountId, [FromQuery] Guid? opportunityId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListActivitiesAsync(leadId, accountId, opportunityId, openOnly, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<ActivityDto>> Create(CreateActivityRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateActivityAsync(request, cancellationToken));

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ActivityDto>> Complete(Guid id, CompleteActivityRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.CompleteActivityAsync(id, request, cancellationToken));
}

[Route("crm/tickets")]
public sealed class TicketsController(ICrmService crm) : CrmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TicketDto>>> List([FromQuery] Guid? accountId, [FromQuery] bool openOnly, CancellationToken cancellationToken) =>
        Ok(await crm.ListTicketsAsync(accountId, openOnly, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDto>> Get(Guid id, CancellationToken cancellationToken) => Respond(await crm.GetTicketAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<TicketDto>> Create(CreateTicketRequest request, CancellationToken cancellationToken) =>
        Created(await crm.CreateTicketAsync(request, cancellationToken));

    [HttpPost("{id:guid}/assign")]
    public async Task<ActionResult<TicketDto>> Assign(Guid id, AssignTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.AssignTicketAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<TicketDto>> Comment(Guid id, TicketCommentRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.CommentTicketAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/resolve")]
    public async Task<ActionResult<TicketDto>> Resolve(Guid id, ResolveTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ResolveTicketAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<TicketDto>> Reopen(Guid id, ReopenTicketRequest request, CancellationToken cancellationToken) =>
        Respond(await crm.ReopenTicketAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<TicketDto>> Close(Guid id, CancellationToken cancellationToken) => Respond(await crm.CloseTicketAsync(id, cancellationToken));
}
