using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject/return should also need a permission (e.g. ledger.rules.approve) once roles exist.
public sealed class PostingRuleService(
    IPostingRuleRepository rules,
    IAccountRepository accounts,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreatePostingRuleRequest> createValidator,
    IValidator<UpdatePostingRuleRequest> updateValidator) : IPostingRuleService
{
    public async Task<IReadOnlyList<PostingRuleDto>> ListAsync(CancellationToken cancellationToken) =>
        (await rules.ListAsync(cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<PostingRuleDto>> GetAsync(string code, CancellationToken cancellationToken)
    {
        var rule = await rules.GetAsync(Normalize(code), track: false, cancellationToken);
        return rule is null ? LedgerErrors.RuleNotFound(code) : rule.ToDto();
    }

    public async Task<Result<PostingRuleDto>> CreateAsync(CreatePostingRuleRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var specs = request.Lines.Select(l => l.ToSpec()).ToList();
        var created = PostingRule.Create(request.Code, request.Description, specs);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var rule = created.Value;
        if (await rules.CodeExistsAsync(rule.Code, cancellationToken))
        {
            return LedgerErrors.RuleCodeTaken(rule.Code);
        }

        var accountsOk = await CheckAccountsAsync(specs, cancellationToken);
        if (accountsOk.IsFailure)
        {
            return accountsOk.Error;
        }

        rule.ApplyApprovalPolicy(approvals, PostingRule.RecordType, currentUser, clock.UtcNow);
        rules.Add(rule);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? rule.ToDto() : LedgerErrors.RuleCodeTaken(rule.Code);
    }

    public async Task<Result<PostingRuleDto>> UpdateAsync(string code, UpdatePostingRuleRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var rule = await rules.GetAsync(Normalize(code), track: true, cancellationToken);
        if (rule is null)
        {
            return LedgerErrors.RuleNotFound(code);
        }

        var specs = request.Lines.Select(l => l.ToSpec()).ToList();
        var accountsOk = await CheckAccountsAsync(specs, cancellationToken);
        if (accountsOk.IsFailure)
        {
            return accountsOk.Error;
        }

        var updated = rule.Update(request.Description, specs);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        rule.ApplyApprovalPolicy(approvals, PostingRule.RecordType, currentUser, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return rule.ToDto();
    }

    public Task<Result<PostingRuleDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, r => r.Approve(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<PostingRuleDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, r => r.Reject(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<PostingRuleDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        DecideAsync(code, r => r.Return(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    private async Task<Result<PostingRuleDto>> DecideAsync(string code, Func<PostingRule, Result> decide, CancellationToken cancellationToken)
    {
        var rule = await rules.GetAsync(Normalize(code), track: true, cancellationToken);
        if (rule is null)
        {
            return LedgerErrors.RuleNotFound(code);
        }

        var decided = decide(rule);
        if (decided.IsFailure)
        {
            return decided.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return rule.ToDto();
    }

    /// <summary>Every account a rule names must exist and be active when the rule is saved (checked again at posting).</summary>
    private async Task<Result> CheckAccountsAsync(IReadOnlyList<PostingRuleLineSpec> specs, CancellationToken cancellationToken)
    {
        var codes = specs.Select(s => s.AccountCode.Trim()).Distinct().ToList();
        var found = (await accounts.GetByCodesAsync(codes, cancellationToken)).ToDictionary(a => a.Code);
        foreach (var code in codes)
        {
            if (!found.TryGetValue(code, out var account))
            {
                return LedgerErrors.AccountNotFound(code);
            }

            if (!account.IsActive)
            {
                return LedgerErrors.AccountInactive(code);
            }
        }

        return Result.Success();
    }

    private static string Normalize(string code) => code.Trim().ToLowerInvariant();
}
