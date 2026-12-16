using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Interfaces;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<AccountDto>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);
}

public interface IPostingRuleService
{
    Task<IReadOnlyList<PostingRuleDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> CreateAsync(CreatePostingRuleRequest request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> UpdateAsync(string code, UpdatePostingRuleRequest request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> ApproveAsync(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> RejectAsync(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<PostingRuleDto>> ReturnAsync(string code, PostingRuleDecisionRequest? request, CancellationToken cancellationToken);
}

public interface IFiscalPeriodService
{
    Task<IReadOnlyList<FiscalPeriodDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> CreateAsync(CreateFiscalPeriodRequest request, CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> CloseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<FiscalPeriodDto>> ReopenAsync(Guid id, CancellationToken cancellationToken);
}

public interface IJournalService
{
    Task<Result<JournalEntryDto>> PostAsync(PostJournalRequest request, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> PostByRuleAsync(PostByRuleRequest request, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> ReverseAsync(Guid id, ReverseJournalRequest request, CancellationToken cancellationToken);
}
