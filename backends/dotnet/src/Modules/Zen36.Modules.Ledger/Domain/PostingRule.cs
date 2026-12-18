using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

public enum PostingSide
{
    Debit,
    Credit,
}

/// <summary>Input for one rule line.</summary>
public sealed record PostingRuleLineSpec(PostingSide Side, string AccountCode, string AmountKey, string? Memo);

/// <summary>One journal line a rule produces for a given set of amounts.</summary>
public sealed record RuleOutputLine(string AccountCode, decimal Debit, decimal Credit, string? Memo);

/// <summary>
/// Configurable posting rule: maps named amounts (net, tax, gross...) to accounts and sides, so modules raise
/// business events ("sales.invoice" with amounts) and never pick accounts themselves (plan.md §6).
/// Maker-checker: a rule posts only when Approved; any edit sends it back to Pending.
/// </summary>
public sealed partial class PostingRule : ApprovableEntity
{
    public const string RecordType = "fin.posting_rule";

    public const int CodeMaxLength = 50;

    private readonly List<PostingRuleLine> _lines = [];

    private PostingRule() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public IReadOnlyList<PostingRuleLine> Lines => _lines;

    public static Result<PostingRule> Create(string code, string description, IReadOnlyList<PostingRuleLineSpec> lines)
    {
        var normalized = (code ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Length > CodeMaxLength || !CodePattern().IsMatch(normalized))
        {
            return LedgerErrors.RuleCodeInvalid;
        }

        var rule = new PostingRule { Code = normalized };
        var set = rule.SetContent(description, lines);
        return set.IsFailure ? set.Error : rule;
    }

    /// <summary>Replaces description and lines; the rule needs approval again.</summary>
    public Result Update(string description, IReadOnlyList<PostingRuleLineSpec> lines)
    {
        var set = SetContent(description, lines);
        if (set.IsSuccess)
        {
            MarkEdited();
        }

        return set;
    }

    /// <summary>Turns named amounts into journal lines. Zero amounts skip their line; unknown or missing keys fail.</summary>
    public Result<IReadOnlyList<RuleOutputLine>> Apply(IReadOnlyDictionary<string, decimal> amounts)
    {
        if (Status != ApprovalStatus.Approved)
        {
            return LedgerErrors.RuleNotApproved(Code, Status);
        }

        var used = _lines.Select(l => l.AmountKey).ToHashSet(StringComparer.Ordinal);
        var unknown = amounts.Keys.FirstOrDefault(k => !used.Contains(k));
        if (unknown is not null)
        {
            return LedgerErrors.RuleAmountUnknown(Code, unknown);
        }

        var output = new List<RuleOutputLine>();
        foreach (var line in _lines.OrderBy(l => l.LineNo))
        {
            if (!amounts.TryGetValue(line.AmountKey, out var amount))
            {
                return LedgerErrors.RuleAmountMissing(Code, line.AmountKey);
            }

            if (amount < 0)
            {
                return LedgerErrors.RuleAmountNegative(line.AmountKey);
            }

            if (amount == 0)
            {
                continue;
            }

            output.Add(line.Side == PostingSide.Debit
                ? new RuleOutputLine(line.AccountCode, amount, 0, line.Memo)
                : new RuleOutputLine(line.AccountCode, 0, amount, line.Memo));
        }

        return output;
    }

    private Result SetContent(string description, IReadOnlyList<PostingRuleLineSpec> lines)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return LedgerErrors.RuleDescriptionRequired;
        }

        if (lines.Count < 2 || lines.All(l => l.Side == PostingSide.Debit) || lines.All(l => l.Side == PostingSide.Credit))
        {
            return LedgerErrors.RuleNeedsBothSides;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            if (!AmountKeyPattern().IsMatch(lines[i].AmountKey ?? string.Empty) || string.IsNullOrWhiteSpace(lines[i].AccountCode))
            {
                return LedgerErrors.RuleLineInvalid(i + 1);
            }
        }

        Description = description.Trim();
        _lines.Clear();
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            _lines.Add(new PostingRuleLine(i + 1, l.Side, l.AccountCode.Trim(), l.AmountKey, string.IsNullOrWhiteSpace(l.Memo) ? null : l.Memo.Trim()));
        }

        return Result.Success();
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z0-9_]+)*$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,29}$")]
    private static partial Regex AmountKeyPattern();
}

/// <summary>A line of a posting rule. Id-only: it lives and dies with its rule (audited through the rule).</summary>
public sealed class PostingRuleLine : Entity
{
    private PostingRuleLine() { } // EF Core

    internal PostingRuleLine(int lineNo, PostingSide side, string accountCode, string amountKey, string? memo)
    {
        LineNo = lineNo;
        Side = side;
        AccountCode = accountCode;
        AmountKey = amountKey;
        Memo = memo;
    }

    public Guid PostingRuleId { get; private set; }

    public int LineNo { get; private set; }

    public PostingSide Side { get; private set; }

    public string AccountCode { get; private set; } = string.Empty;

    public string AmountKey { get; private set; } = string.Empty;

    public string? Memo { get; private set; }
}
