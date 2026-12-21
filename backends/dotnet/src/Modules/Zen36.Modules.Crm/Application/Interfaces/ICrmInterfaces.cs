using Zen36.Modules.Crm.Application.Dtos;
using Zen36.Modules.Crm.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Crm.Application.Interfaces;

public interface ICrmRepository
{
    Task<IReadOnlyList<CrmAccount>> ListAccountsAsync(string? search, CancellationToken cancellationToken);

    Task<CrmAccount?> GetAccountAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> AccountNameExistsAsync(string name, CancellationToken cancellationToken);

    void Add(CrmAccount account);

    Task<IReadOnlyList<Contact>> ListContactsAsync(Guid? accountId, CancellationToken cancellationToken);

    Task<Contact?> GetContactAsync(Guid id, CancellationToken cancellationToken);

    void Add(Contact contact);

    Task<IReadOnlyList<Lead>> ListLeadsAsync(bool openOnly, CancellationToken cancellationToken);

    Task<Lead?> GetLeadAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Lead lead);

    Task<IReadOnlyList<Opportunity>> ListOpportunitiesAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken);

    Task<Opportunity?> GetOpportunityAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Opportunity opportunity);

    Task<IReadOnlyList<Activity>> ListActivitiesAsync(Guid? leadId, Guid? accountId, Guid? opportunityId, bool openOnly, CancellationToken cancellationToken);

    Task<Activity?> GetActivityAsync(Guid id, CancellationToken cancellationToken);

    void Add(Activity activity);

    Task<IReadOnlyList<Ticket>> ListTicketsAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken);

    Task<Ticket?> GetTicketAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Ticket ticket);
}

public interface ICrmUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (e.g. an account name saved by someone else meanwhile).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface ICrmService
{
    Task<IReadOnlyList<AccountDto>> ListAccountsAsync(string? search, CancellationToken cancellationToken);

    Task<Result<AccountDto>> GetAccountAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<AccountDto>> CreateAccountAsync(CreateAccountRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? accountId, CancellationToken cancellationToken);

    Task<Result<ContactDto>> CreateContactAsync(CreateContactRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<LeadDto>> ListLeadsAsync(bool openOnly, CancellationToken cancellationToken);

    Task<Result<LeadDto>> GetLeadAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<LeadDto>> CreateLeadAsync(CreateLeadRequest request, CancellationToken cancellationToken);

    Task<Result<LeadDto>> QualifyLeadAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<LeadDto>> DisqualifyLeadAsync(Guid id, DisqualifyLeadRequest request, CancellationToken cancellationToken);

    Task<Result<LeadDto>> ConvertLeadAsync(Guid id, ConvertLeadRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken);

    Task<Result<OpportunityDto>> GetOpportunityAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<OpportunityDto>> CreateOpportunityAsync(CreateOpportunityRequest request, CancellationToken cancellationToken);

    Task<Result<OpportunityDto>> MoveStageAsync(Guid id, MoveStageRequest request, CancellationToken cancellationToken);

    Task<Result<OpportunityDto>> WinAsync(Guid id, WinOpportunityRequest? request, CancellationToken cancellationToken);

    Task<Result<OpportunityDto>> LoseAsync(Guid id, LoseOpportunityRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<PipelineRowDto>> PipelineAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(Guid? leadId, Guid? accountId, Guid? opportunityId, bool openOnly, CancellationToken cancellationToken);

    Task<Result<ActivityDto>> CreateActivityAsync(CreateActivityRequest request, CancellationToken cancellationToken);

    Task<Result<ActivityDto>> CompleteActivityAsync(Guid id, CompleteActivityRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<TicketDto>> ListTicketsAsync(Guid? accountId, bool openOnly, CancellationToken cancellationToken);

    Task<Result<TicketDto>> GetTicketAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TicketDto>> CreateTicketAsync(CreateTicketRequest request, CancellationToken cancellationToken);

    Task<Result<TicketDto>> AssignTicketAsync(Guid id, AssignTicketRequest request, CancellationToken cancellationToken);

    Task<Result<TicketDto>> CommentTicketAsync(Guid id, TicketCommentRequest request, CancellationToken cancellationToken);

    Task<Result<TicketDto>> ResolveTicketAsync(Guid id, ResolveTicketRequest request, CancellationToken cancellationToken);

    Task<Result<TicketDto>> ReopenTicketAsync(Guid id, ReopenTicketRequest request, CancellationToken cancellationToken);

    Task<Result<TicketDto>> CloseTicketAsync(Guid id, CancellationToken cancellationToken);
}
