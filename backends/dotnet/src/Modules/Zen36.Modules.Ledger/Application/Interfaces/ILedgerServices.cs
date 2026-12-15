using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Interfaces;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<AccountDto>> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);
}

public interface IJournalService
{
    Task<Result<JournalEntryDto>> PostAsync(PostJournalRequest request, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<JournalEntryDto>> ReverseAsync(Guid id, ReverseJournalRequest request, CancellationToken cancellationToken);
}
