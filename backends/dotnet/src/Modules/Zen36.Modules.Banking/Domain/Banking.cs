using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Banking.Domain;

public static class BnkErrors
{
    public static Error Invalid(string message) => Error.Validation("bnk.invalid", message);

    public static Error NotFound(string what, string key) => Error.NotFound("bnk.not_found", $"{what} '{key}' was not found.");

    public static Error Exists(string what, string key) => Error.Conflict("bnk.exists", $"{what} '{key}' already exists.");

    public static Error Rule(string code, string message) => Error.Rule($"bnk.{code}", message);

    public static readonly Error GatewayOff = Error.Rule("bnk.gateway_off", "The core banking link is off: set Banking:Gateway:Mode (Simulate until an adapter is installed).");

    public static readonly Error Busy = Error.Conflict("bnk.busy", "Someone else raised a request at the same moment. Try again.");

    internal static Result Code(string? value, int max, string what, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is 0 || normalized.Length > max || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '_' or '.'))
            ? Invalid($"{what}: 1 to {max} letters, digits, '-', '/', '_' or '.'.")
            : Result.Success();
    }

    internal static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static string? Opt(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Role codes upper-cased, distinct and sorted, joined with commas (so two role sets compare as text).</summary>
    internal static Result<string> Roles(IEnumerable<string>? roles)
    {
        var list = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var r in roles ?? [])
        {
            if (Code(r, 30, "Core role", out var c) is { IsFailure: true } bad)
            {
                return bad.Error;
            }

            list.Add(c);
        }

        return list.Count is 0 or > 20 ? Invalid("1 to 20 core banking roles are required.") : string.Join(',', list);
    }
}

/// <summary>An ERP branch (org unit code) and the core banking branch code it stands for.</summary>
public sealed class BranchMap : AuditableEntity
{
    private BranchMap() { } // EF Core

    public string OrgUnitCode { get; private set; } = string.Empty;

    public string CoreBranchCode { get; private set; } = string.Empty;

    public static Result<BranchMap> Create(string orgUnitCode, string coreBranchCode)
    {
        var m = new BranchMap();
        if (BnkErrors.Code(orgUnitCode, 30, "Org unit", out var o) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        m.OrgUnitCode = o;
        var set = m.Set(coreBranchCode);
        return set.IsFailure ? set.Error : m;
    }

    public Result Set(string coreBranchCode)
    {
        if (BnkErrors.Code(coreBranchCode, 20, "Core branch", out var c) is { IsFailure: true } bad)
        {
            return bad;
        }

        CoreBranchCode = c;
        return Result.Success();
    }
}

/// <summary>
/// The core banking roles a job gets. A map for the job in a department beats the map for the job anywhere (Department null).
/// </summary>
public sealed class RoleMap : AuditableEntity
{
    private RoleMap() { } // EF Core

    public string JobTitle { get; private set; } = string.Empty;

    public string? Department { get; private set; }

    public string Roles { get; private set; } = string.Empty;

    public static Result<RoleMap> Create(string jobTitle, string? department, IEnumerable<string> roles)
    {
        if (!BnkErrors.Text(jobTitle, 100) || (department?.Trim().Length ?? 0) > 100)
        {
            return BnkErrors.Invalid("Job title (up to 100) is required; department up to 100.");
        }

        var m = new RoleMap { JobTitle = jobTitle.Trim().ToUpperInvariant(), Department = BnkErrors.Opt(department)?.ToUpperInvariant() };
        var set = m.Set(roles);
        return set.IsFailure ? set.Error : m;
    }

    public Result Set(IEnumerable<string> roles)
    {
        var r = BnkErrors.Roles(roles);
        if (r.IsFailure)
        {
            return r.Error;
        }

        Roles = r.Value;
        return Result.Success();
    }

    public static RoleMap? For(IEnumerable<RoleMap> maps, string? jobTitle, string? department)
    {
        var job = jobTitle?.Trim().ToUpperInvariant();
        var dept = department?.Trim().ToUpperInvariant();
        return job is null ? null : maps.FirstOrDefault(m => m.JobTitle == job && m.Department == dept) ?? maps.FirstOrDefault(m => m.JobTitle == job && m.Department is null);
    }
}

public enum CoreUserStatus
{
    Active = 1,
    Disabled = 2,
}

/// <summary>Our copy of a staff member's user in the core banking system, as last applied there.</summary>
public sealed class CoreUser : AuditableEntity
{
    private CoreUser() { } // EF Core

    public string StaffCode { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string CoreUserId { get; private set; } = string.Empty;

    public string CoreBranchCode { get; private set; } = string.Empty;

    public string Roles { get; private set; } = string.Empty;

    public CoreUserStatus Status { get; private set; }

    public DateTimeOffset? DisabledAt { get; private set; }

    /// <summary>A user that already exists in core banking (first load) or was just created there.</summary>
    public static Result<CoreUser> Register(string staffCode, string name, string coreUserId, string coreBranch, IEnumerable<string> roles)
    {
        if (BnkErrors.Code(staffCode, 30, "Staff code", out var s) is { IsFailure: true } b1 || BnkErrors.Code(coreUserId, 50, "Core user id", out var u) is { IsFailure: true } b2
            || BnkErrors.Code(coreBranch, 20, "Core branch", out var br) is { IsFailure: true } b3)
        {
            return BnkErrors.Invalid("Staff code, core user id and core branch are required (letters, digits, '-', '/', '_', '.').");
        }

        var r = BnkErrors.Roles(roles);
        if (r.IsFailure || !BnkErrors.Text(name, 200))
        {
            return r.IsFailure ? r.Error : BnkErrors.Invalid("Name (up to 200) is required.");
        }

        return new CoreUser { StaffCode = s, Name = name.Trim(), CoreUserId = u, CoreBranchCode = br, Roles = r.Value, Status = CoreUserStatus.Active };
    }

    internal void Applied(AccessKind kind, string coreBranch, string roles, DateTimeOffset at)
    {
        switch (kind)
        {
            case AccessKind.Disable:
                (Status, DisabledAt) = (CoreUserStatus.Disabled, at);
                break;
            default:
                (Status, DisabledAt, CoreBranchCode, Roles) = (CoreUserStatus.Active, null, coreBranch, roles);
                break;
        }
    }
}

public enum AccessKind
{
    Create = 1,
    Change = 2,
    Disable = 3,
    Enable = 4,
}

/// <summary>Why access changes: a new member of staff, a move (job, department, branch), a leaver, or a manual request.</summary>
public enum AccessReason
{
    Joiner = 1,
    Mover = 2,
    Leaver = 3,
    Manual = 4,
}

public enum AccessStatus
{
    PendingApproval = 1,
    Approved = 2,
    Done = 3,
    Failed = 4,
    Rejected = 5,
}

/// <summary>
/// A change to a staff member's core banking user. Creates, changes and enables need a second person's approval;
/// disables are approved at once so a leaver loses access the same day. Approved requests are sent through the gateway.
/// </summary>
public sealed class AccessRequest : AuditableEntity
{
    private AccessRequest() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public AccessKind Kind { get; private set; }

    public AccessReason Reason { get; private set; }

    public string StaffCode { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string CoreBranchCode { get; private set; } = string.Empty;

    public string Roles { get; private set; } = string.Empty;

    public string? Note { get; private set; }

    public AccessStatus Status { get; private set; }

    public string RequestedBy { get; private set; } = string.Empty;

    public string? ApprovedBy { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public string? CoreUserId { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsOpen => Status is AccessStatus.PendingApproval or AccessStatus.Approved or AccessStatus.Failed;

    public static Result<AccessRequest> Raise(string number, AccessKind kind, AccessReason reason, string staffCode, string name, string coreBranch, string roles,
        string? note, string by)
    {
        if (!Enum.IsDefined(kind) || !Enum.IsDefined(reason) || (note?.Trim().Length ?? 0) > 300 || !BnkErrors.Text(name, 200))
        {
            return BnkErrors.Invalid("Kind, reason and name are required; note up to 300.");
        }

        var r = new AccessRequest
        {
            Number = number, Kind = kind, Reason = reason, StaffCode = staffCode, Name = name.Trim(), CoreBranchCode = coreBranch, Roles = roles,
            Note = BnkErrors.Opt(note), RequestedBy = by, Status = AccessStatus.PendingApproval,
        };
        if (kind == AccessKind.Disable)
        {
            (r.Status, r.ApprovedBy) = (AccessStatus.Approved, by);
        }

        return r;
    }

    public Result Approve(string by)
    {
        if (Status != AccessStatus.PendingApproval)
        {
            return BnkErrors.Rule("request_state", $"Request {Number} is {Status}.");
        }

        if (string.Equals(by, RequestedBy, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Forbidden("bnk.same_person", "A request is approved by someone other than who raised it.");
        }

        (Status, ApprovedBy) = (AccessStatus.Approved, by);
        return Result.Success();
    }

    public Result Reject(string by, string reason)
    {
        if (Kind == AccessKind.Disable)
        {
            return BnkErrors.Rule("disable_stays", "A disable is not rejected: fix the cause and retry it.");
        }

        if (Status is not (AccessStatus.PendingApproval or AccessStatus.Failed) || !BnkErrors.Text(reason, 300))
        {
            return Status is AccessStatus.PendingApproval or AccessStatus.Failed ? BnkErrors.Invalid("A reason (up to 300) is required.")
                : BnkErrors.Rule("request_state", $"Request {Number} is {Status}.");
        }

        (Status, ApprovedBy, LastError) = (AccessStatus.Rejected, by, reason.Trim());
        return Result.Success();
    }

    /// <summary>Sends a failed request once more, also after its last automatic attempt; a disable that failed has no other way out.</summary>
    public Result Retry()
    {
        if (Status != AccessStatus.Failed)
        {
            return BnkErrors.Rule("request_state", $"Request {Number} is {Status}.");
        }

        Status = AccessStatus.Approved;
        return Result.Success();
    }

    internal void Succeeded(string coreUserId, DateTimeOffset at) => (Status, CoreUserId, CompletedAt, LastError, Attempts) = (AccessStatus.Done, coreUserId, at, null, Attempts + 1);

    /// <summary>The staff member left: a pending create, change or enable is dropped (the disable replaces it).</summary>
    internal void Superseded() => (Status, LastError) = (AccessStatus.Rejected, "Superseded: the staff member left.");

    internal void FailedWith(string error) => (Status, LastError, Attempts) = (AccessStatus.Failed, error.Length > 500 ? error[..500] : error, Attempts + 1);
}

public enum GlBatchStatus
{
    Imported = 1,
    Posted = 2,
}

/// <summary>A core banking system's GL totals for one business day, posted to the ERP ledger through the account map.</summary>
public sealed class CoreGlBatch : AuditableEntity
{
    private readonly List<CoreGlLine> lines = [];

    private CoreGlBatch() { } // EF Core

    public DateOnly BusinessDate { get; private set; }

    public GlBatchStatus Status { get; private set; }

    public long? JournalNumber { get; private set; }

    public Guid? JournalId { get; private set; }

    public string? PostedBy { get; private set; }

    public IReadOnlyList<CoreGlLine> Lines => lines;

    public decimal Debit => lines.Sum(l => l.Debit);

    public decimal Credit => lines.Sum(l => l.Credit);

    public static Result<CoreGlBatch> Import(DateOnly date, IReadOnlyList<(string Account, string? Name, decimal Debit, decimal Credit)> input)
    {
        if (input.Count is 0 or > 5000)
        {
            return BnkErrors.Invalid("1 to 5000 lines are required.");
        }

        var batch = new CoreGlBatch { BusinessDate = date, Status = GlBatchStatus.Imported };
        foreach (var (account, name, debit, credit) in input)
        {
            if (BnkErrors.Code(account, 40, "Core account", out var a) is { IsFailure: true } bad)
            {
                return bad.Error;
            }

            if (debit < 0 || credit < 0 || decimal.Round(debit, 2) != debit || decimal.Round(credit, 2) != credit || debit + credit == 0)
            {
                return BnkErrors.Invalid($"Core account {a}: debit and credit in cents, not negative, not both zero.");
            }

            batch.lines.Add(new CoreGlLine(batch.Id, a, BnkErrors.Opt(name), debit, credit));
        }

        return batch.Debit == batch.Credit ? batch : BnkErrors.Rule("unbalanced", $"Debits {batch.Debit:N2} and credits {batch.Credit:N2} differ.");
    }

    internal void Posted(Guid journalId, long journalNumber, string by) =>
        (Status, JournalId, JournalNumber, PostedBy) = (GlBatchStatus.Posted, journalId, journalNumber, by);
}

public sealed class CoreGlLine : Entity
{
    private CoreGlLine() { } // EF Core

    internal CoreGlLine(Guid batchId, string account, string? name, decimal debit, decimal credit) =>
        (BatchId, CoreAccount, Name, Debit, Credit) = (batchId, account, name, debit, credit);

    public Guid BatchId { get; private set; }

    public string CoreAccount { get; private set; } = string.Empty;

    public string? Name { get; private set; }

    public decimal Debit { get; private set; }

    public decimal Credit { get; private set; }
}

/// <summary>A core banking GL account and the ERP ledger account its totals post to (many core accounts may share one).</summary>
public sealed class GlMap : AuditableEntity
{
    private GlMap() { } // EF Core

    public string CoreAccount { get; private set; } = string.Empty;

    public string AccountCode { get; private set; } = string.Empty;

    public static Result<GlMap> Create(string coreAccount, string accountCode)
    {
        if (BnkErrors.Code(coreAccount, 40, "Core account", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var m = new GlMap { CoreAccount = c };
        var set = m.Set(accountCode);
        return set.IsFailure ? set.Error : m;
    }

    public Result Set(string accountCode)
    {
        if (!BnkErrors.Text(accountCode, 20))
        {
            return BnkErrors.Invalid("Ledger account code (up to 20) is required.");
        }

        AccountCode = accountCode.Trim();
        return Result.Success();
    }
}
