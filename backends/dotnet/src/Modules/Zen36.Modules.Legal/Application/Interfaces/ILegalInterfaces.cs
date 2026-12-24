using Zen36.Modules.Legal.Application.Dtos;
using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Legal.Application.Interfaces;

public interface ILegalRepository
{
    Task<IReadOnlyList<LegalContract>> ListContractsAsync(CancellationToken cancellationToken);

    Task<LegalContract?> GetContractAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(LegalContract contract);

    Task<IReadOnlyList<LegalCase>> ListCasesAsync(bool openOnly, CancellationToken cancellationToken);

    Task<LegalCase?> GetCaseAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(LegalCase legalCase);

    Task<IReadOnlyList<Obligation>> ListObligationsAsync(CancellationToken cancellationToken);

    Task<Obligation?> GetObligationAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(Obligation obligation);

    Task<IReadOnlyList<LegalFee>> ListFeesAsync(Guid? caseId, Guid? contractId, CancellationToken cancellationToken);

    void Add(LegalFee fee);
}

public interface ILegalUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;
}

public interface ILegalService
{
    Task<IReadOnlyList<ContractDto>> ListContractsAsync(CancellationToken cancellationToken);

    Task<Result<ContractDto>> GetContractAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ContractDto>> CreateContractAsync(CreateContractRequest request, CancellationToken cancellationToken);

    Task<Result<ContractDto>> CorrectContractAsync(Guid id, CreateContractRequest request, CancellationToken cancellationToken);

    Task<Result<ContractDto>> ApproveContractAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ContractDto>> RejectContractAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<ContractDto>> RenewContractAsync(Guid id, RenewContractRequest request, CancellationToken cancellationToken);

    Task<Result<ContractDto>> TerminateContractAsync(Guid id, TerminateContractRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<CaseDto>> ListCasesAsync(bool openOnly, CancellationToken cancellationToken);

    Task<Result<CaseDto>> GetCaseAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<CaseDto>> CreateCaseAsync(CreateCaseRequest request, CancellationToken cancellationToken);

    Task<Result<CaseDto>> UpdateCaseAsync(Guid id, CreateCaseRequest request, CancellationToken cancellationToken);

    Task<Result<CaseDto>> AddCaseEventAsync(Guid id, AddCaseEventRequest request, CancellationToken cancellationToken);

    Task<Result<CaseDto>> CloseCaseAsync(Guid id, CloseCaseRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ObligationDto>> ListObligationsAsync(CancellationToken cancellationToken);

    Task<Result<ObligationDto>> CreateObligationAsync(CreateObligationRequest request, CancellationToken cancellationToken);

    Task<Result<ObligationDto>> UpdateObligationAsync(Guid id, UpdateObligationRequest request, CancellationToken cancellationToken);

    Task<Result<ObligationDto>> CompleteObligationAsync(Guid id, CompleteObligationRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<LegalFeeDto>> ListFeesAsync(Guid? caseId, Guid? contractId, CancellationToken cancellationToken);

    Task<Result<LegalFeeDto>> CreateFeeAsync(CreateLegalFeeRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReminderDto>> RemindersAsync(DateOnly? asOf, int? days, CancellationToken cancellationToken);
}
