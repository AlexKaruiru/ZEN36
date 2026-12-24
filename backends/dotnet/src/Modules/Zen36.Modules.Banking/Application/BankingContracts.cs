using Zen36.Modules.Banking.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Banking.Application;

public interface IBankingRepository
{
    Task<List<T>> ListAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;
}

public interface IBankingUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key violation (the change is dropped).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>The link to the core banking system's user administration. One adapter per product (T24, Flexcube, Finacle, BR.NET...).</summary>
public interface ICoreBankingGateway
{
    bool Enabled { get; }

    /// <summary>Applies the change in core banking and returns the core user id.</summary>
    Task<Result<string>> ApplyAsync(CoreAccessCommand command, CancellationToken cancellationToken);
}

public sealed record CoreAccessCommand(string RequestNumber, AccessKind Kind, string StaffCode, string Name, string? CoreUserId, string CoreBranchCode, IReadOnlyList<string> Roles);

public sealed record BranchMapRequest(string OrgUnitCode, string CoreBranchCode);

public sealed record BranchMapDto(Guid Id, string OrgUnitCode, string CoreBranchCode);

public sealed record RoleMapRequest(string JobTitle, IReadOnlyList<string> Roles, string? Department = null);

public sealed record RoleMapDto(Guid Id, string JobTitle, string? Department, IReadOnlyList<string> Roles);

public sealed record GlMapRequest(string CoreAccount, string AccountCode);

public sealed record GlMapDto(Guid Id, string CoreAccount, string AccountCode);

/// <summary>A user that already exists in core banking, loaded once when the link starts.</summary>
public sealed record RegisterCoreUserRequest(string StaffCode, string Name, string CoreUserId, string CoreBranchCode, IReadOnlyList<string> Roles);

public sealed record CoreUserDto(string StaffCode, string Name, string CoreUserId, string CoreBranchCode, IReadOnlyList<string> Roles, CoreUserStatus Status, DateTimeOffset? DisabledAt);

/// <summary>Branch and roles default to the staff member's mapped ones.</summary>
public sealed record RaiseAccessRequest(string StaffCode, AccessKind Kind, string? CoreBranchCode = null, IReadOnlyList<string>? Roles = null, string? Note = null);

public sealed record RejectAccessRequest(string Reason);

public sealed record AccessRequestDto(string Number, AccessKind Kind, AccessReason Reason, string StaffCode, string Name, string CoreBranchCode, IReadOnlyList<string> Roles,
    string? Note, AccessStatus Status, string RequestedBy, string? ApprovedBy, int Attempts, string? LastError, string? CoreUserId, DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record SkippedStaffDto(string StaffCode, string Name, string Reason);

/// <summary>What a sync with HR raised, and staff it could not handle.</summary>
public sealed record AccessSyncDto(DateOnly AsOf, IReadOnlyList<AccessRequestDto> Raised, IReadOnlyList<SkippedStaffDto> Skipped, IReadOnlyList<string> UnknownStaff);

public sealed record AccessProcessDto(int Done, int Failed, IReadOnlyList<AccessRequestDto> Requests);

public sealed record GlLineInput(string CoreAccount, decimal Debit, decimal Credit, string? Name = null);

public sealed record ImportGlRequest(DateOnly BusinessDate, IReadOnlyList<GlLineInput> Lines);

public sealed record GlLineDto(string CoreAccount, string? Name, decimal Debit, decimal Credit, string? AccountCode);

public sealed record GlBatchDto(DateOnly BusinessDate, GlBatchStatus Status, decimal Debit, decimal Credit, long? JournalNumber, Guid? JournalId, string? PostedBy,
    IReadOnlyList<GlLineDto> Lines);

/// <summary>A day in the list. Unmapped = core accounts without a ledger account: the day cannot be posted yet.</summary>
public sealed record GlDayDto(DateOnly BusinessDate, GlBatchStatus Status, decimal Debit, decimal Credit, int Lines, int Unmapped, long? JournalNumber);

/// <summary>What the forms offer, for users who may see neither HR, the organisation nor the ledger.</summary>
/// <param name="LinkOn">False: approved access requests cannot be sent yet.</param>
/// <param name="Staff">Empty for users who only handle GL totals.</param>
public sealed record BankingChoicesDto(string SystemName, bool LinkOn, string? DefaultCoreBranch, IReadOnlyList<StaffChoiceDto> Staff, IReadOnlyList<BankingChoiceDto> Branches,
    IReadOnlyList<BankingAccountDto> Accounts);

public sealed record StaffChoiceDto(string Code, string Name, string? Department, string? JobTitle, bool IsActive);

public sealed record BankingChoiceDto(string Code, string Name);

public sealed record BankingAccountDto(string Code, string Name, string Type);
