using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Dtos;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.
public sealed record PostingRuleLineRequest(PostingSide Side, string AccountCode, string AmountKey, string? Memo);

public sealed record CreatePostingRuleRequest(string Code, string Description, IReadOnlyList<PostingRuleLineRequest> Lines);

public sealed record UpdatePostingRuleRequest(string Description, IReadOnlyList<PostingRuleLineRequest> Lines);

/// <param name="ChangedAt">Of the record as the checker saw it; refused when it was corrected since. Null: not checked.</param>
public sealed record ApprovalDecisionRequest(string? Remarks, DateTimeOffset? ChangedAt = null);

public sealed record PostingRuleLineDto(int LineNo, PostingSide Side, string AccountCode, string AmountKey, string? Memo);

public sealed record PostingRuleDto(
    Guid Id,
    string Code,
    string Description,
    ApprovalStatus Status,
    string? VerifiedBy,
    DateTimeOffset? VerifiedAt,
    string? VerifierRemarks,
    string? ChangedBy,
    IReadOnlyList<PostingRuleLineDto> Lines);

public sealed record PostByRuleRequest(
    string RuleCode,
    DateOnly EntryDate,
    string? Reference,
    string Description,
    IReadOnlyDictionary<string, decimal> Amounts);
