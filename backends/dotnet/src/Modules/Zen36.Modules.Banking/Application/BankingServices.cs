using Microsoft.Extensions.Options;
using Zen36.Modules.Banking.Domain;
using Zen36.Modules.Hr.Contracts;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Banking.Application;

/// <summary>Branch, role and GL account maps, and the register of core banking users.</summary>
public sealed class BankingSetupService(IBankingRepository store, IBankingUnitOfWork unitOfWork, IOrganisation organisation, IAccountList accounts)
{
    private static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public async Task<IReadOnlyList<BranchMapDto>> BranchMapsAsync(CancellationToken ct) =>
        [.. (await store.ListAsync<BranchMap>(null, ct)).OrderBy(m => m.OrgUnitCode).Select(m => new BranchMapDto(m.Id, m.OrgUnitCode, m.CoreBranchCode))];

    public async Task<Result<BranchMapDto>> SetBranchMapAsync(BranchMapRequest r, CancellationToken ct)
    {
        if (await organisation.FindAsync(Norm(r.OrgUnitCode), ct) is not { Kind: "Branch" or "Company" })
        {
            return BnkErrors.NotFound("Branch", Norm(r.OrgUnitCode));
        }

        var map = (await store.ListAsync<BranchMap>(m => m.OrgUnitCode == Norm(r.OrgUnitCode), ct)).FirstOrDefault();
        if (map is null)
        {
            var created = BranchMap.Create(r.OrgUnitCode, r.CoreBranchCode);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(map = created.Value);
        }
        else if (map.Set(r.CoreBranchCode) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new BranchMapDto(map.Id, map.OrgUnitCode, map.CoreBranchCode);
    }

    public async Task<IReadOnlyList<RoleMapDto>> RoleMapsAsync(CancellationToken ct) =>
        [.. (await store.ListAsync<RoleMap>(null, ct)).OrderBy(m => m.JobTitle).ThenBy(m => m.Department).Select(Dto)];

    /// <summary>Sets the roles of a job (in a department, or anywhere when no department is given).</summary>
    public async Task<Result<RoleMapDto>> SetRoleMapAsync(RoleMapRequest r, CancellationToken ct)
    {
        var job = (r.JobTitle ?? string.Empty).Trim().ToUpperInvariant();
        var dept = BnkErrors.Opt(r.Department)?.ToUpperInvariant();
        var map = (await store.ListAsync<RoleMap>(m => m.JobTitle == job && m.Department == dept, ct)).FirstOrDefault();
        if (map is null)
        {
            var created = RoleMap.Create(r.JobTitle!, r.Department, r.Roles);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(map = created.Value);
        }
        else if (map.Set(r.Roles) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(map);
    }

    /// <summary>Removes a branch, role or GL account map. What was already sent or posted through it stays.</summary>
    public async Task<Result> RemoveMapAsync<T>(Guid id, CancellationToken ct)
        where T : Entity
    {
        if ((await store.ListAsync<T>(m => m.Id == id, ct)).FirstOrDefault() is not { } map)
        {
            return BnkErrors.NotFound("Map", id.ToString());
        }

        store.Remove(map);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<GlMapDto>> GlMapsAsync(CancellationToken ct) =>
        [.. (await store.ListAsync<GlMap>(null, ct)).OrderBy(m => m.CoreAccount).Select(m => new GlMapDto(m.Id, m.CoreAccount, m.AccountCode))];

    public async Task<Result<GlMapDto>> SetGlMapAsync(GlMapRequest r, CancellationToken ct)
    {
        var account = (r.AccountCode ?? string.Empty).Trim();
        if (account.Length > 0 && !(await accounts.ListActiveAsync(ct)).Any(a => a.Code == account))
        {
            return BnkErrors.NotFound("Ledger account", account);
        }

        var map = (await store.ListAsync<GlMap>(m => m.CoreAccount == Norm(r.CoreAccount), ct)).FirstOrDefault();
        if (map is null)
        {
            var created = GlMap.Create(r.CoreAccount, account);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(map = created.Value);
        }
        else if (map.Set(account) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return new GlMapDto(map.Id, map.CoreAccount, map.AccountCode);
    }

    private static RoleMapDto Dto(RoleMap m) => new(m.Id, m.JobTitle, m.Department, m.Roles.Split(','));
}

/// <summary>
/// Staff access to core banking: syncs with HR (joiners, movers, leavers), manual requests, maker-checker approval,
/// sending approved changes through the gateway, and the register of core users.
/// </summary>
public sealed class AccessService(IBankingRepository store, IBankingUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IStaffDirectory staff,
    IOrganisation organisation, ICoreBankingGateway gateway, IOptions<BankingOptions> options)
{
    private string Me => currentUser.UserName ?? string.Empty;

    private static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public async Task<IReadOnlyList<CoreUserDto>> CoreUsersAsync(CoreUserStatus? status, CancellationToken ct) =>
        [.. (await store.ListAsync<CoreUser>(u => status == null || u.Status == status, ct)).OrderBy(u => u.StaffCode).Select(Dto)];

    /// <summary>First load: a user that already exists in core banking (recorded as a done request, so the access history starts here).</summary>
    public async Task<Result<CoreUserDto>> RegisterAsync(RegisterCoreUserRequest r, CancellationToken ct)
    {
        var created = CoreUser.Register(r.StaffCode, r.Name, r.CoreUserId, r.CoreBranchCode, r.Roles);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var u = created.Value;
        var request = AccessRequest.Raise(await NumberAsync(ct), AccessKind.Create, AccessReason.Manual, u.StaffCode, u.Name, u.CoreBranchCode, u.Roles,
            "Existing user loaded from core banking", Me).Value;
        request.Succeeded(u.CoreUserId, clock.UtcNow);
        store.Add(u);
        store.Add(request);
        return await unitOfWork.TrySaveChangesAsync(ct) ? Dto(u) : BnkErrors.Exists("Core user for staff", u.StaffCode);
    }

    /// <summary>
    /// Compares HR with the core user register on a date: active staff without a user get a create (or an enable if
    /// disabled), staff whose mapped roles or branch changed get a change, leavers with an active user get a disable
    /// (approved at once; pending requests for them are dropped). Staff with an open request are left alone.
    /// </summary>
    public async Task<Result<AccessSyncDto>> SyncAsync(DateOnly? asOf, CancellationToken ct)
    {
        var date = asOf ?? clock.Today;
        var people = await staff.ListAsync(ct);
        var users = (await store.ListAsync<CoreUser>(null, ct)).ToDictionary(u => u.StaffCode);
        var open = (await store.ListAsync<AccessRequest>(r => r.Status == AccessStatus.PendingApproval || r.Status == AccessStatus.Approved || r.Status == AccessStatus.Failed, ct))
            .GroupBy(r => r.StaffCode).ToDictionary(g => g.Key, g => g.ToList());
        var roleMaps = await store.ListAsync<RoleMap>(null, ct);
        var raised = new List<AccessRequest>();
        var skipped = new List<SkippedStaffDto>();
        var seq = await SequenceAsync(ct);
        var superseded = false;
        foreach (var person in people.Where(p => p.HireDate <= date))
        {
            var code = Norm(person.Code);
            users.TryGetValue(code, out var user);
            var pending = open.GetValueOrDefault(code) ?? [];
            if (!person.IsActiveOn(date))
            {
                if (user is { Status: CoreUserStatus.Active } && !pending.Any(r => r.Kind == AccessKind.Disable))
                {
                    pending.ForEach(r => r.Superseded());
                    superseded |= pending.Count > 0;
                    raised.Add(AccessRequest.Raise(Number(++seq), AccessKind.Disable, AccessReason.Leaver, code, person.Name, user.CoreBranchCode, user.Roles,
                        $"Left on {person.ExitDate:yyyy-MM-dd}", Me).Value);
                }

                continue;
            }

            if (pending.Count > 0)
            {
                continue;
            }

            var target = await TargetAsync(person, roleMaps, ct);
            if (target.Error is { } why)
            {
                skipped.Add(new(code, person.Name, why));
                continue;
            }

            var (branch, roles) = (target.Branch!, target.Roles!);
            (AccessKind Kind, AccessReason Reason)? change = user switch
            {
                null => (AccessKind.Create, AccessReason.Joiner),
                { Status: CoreUserStatus.Disabled } => (AccessKind.Enable, AccessReason.Joiner),
                _ when user.Roles != roles || user.CoreBranchCode != branch => (AccessKind.Change, AccessReason.Mover),
                _ => null,
            };
            if (change is { } c)
            {
                raised.Add(AccessRequest.Raise(Number(++seq), c.Kind, c.Reason, code, person.Name, branch, roles, null, Me).Value);
            }
        }

        if (superseded)
        {
            await unitOfWork.SaveChangesAsync(ct); // close the dropped requests before their disables (one open request per staff)
        }

        raised.ForEach(store.Add);
        if (!await unitOfWork.TrySaveChangesAsync(ct))
        {
            return BnkErrors.Busy;
        }

        var known = people.Select(p => Norm(p.Code)).ToHashSet();
        return new AccessSyncDto(date, [.. raised.Select(Dto)], skipped, [.. users.Keys.Where(k => !known.Contains(k)).Order()]);
    }

    public async Task<Result<AccessRequestDto>> RaiseAsync(RaiseAccessRequest r, CancellationToken ct)
    {
        var code = Norm(r.StaffCode);
        if ((await staff.ListAsync(ct)).FirstOrDefault(p => Norm(p.Code) == code) is not { } person)
        {
            return BnkErrors.NotFound("Staff", code);
        }

        if ((await store.ListAsync<AccessRequest>(x => x.StaffCode == code && (x.Status == AccessStatus.PendingApproval || x.Status == AccessStatus.Approved
                || x.Status == AccessStatus.Failed), ct)).Count > 0)
        {
            return BnkErrors.Rule("open_request", $"Staff {code} already has an open request.");
        }

        var user = (await store.ListAsync<CoreUser>(u => u.StaffCode == code, ct)).FirstOrDefault();
        var fits = (r.Kind, user?.Status) switch
        {
            (AccessKind.Create, null) => true,
            (AccessKind.Change or AccessKind.Disable, CoreUserStatus.Active) => true,
            (AccessKind.Enable, CoreUserStatus.Disabled) => true,
            _ => false,
        };
        if (!fits)
        {
            return BnkErrors.Rule("kind", $"A {r.Kind} does not fit staff {code} (core user {(user is null ? "none" : user.Status.ToString())}).");
        }

        if (r.Kind != AccessKind.Disable && !person.IsActiveOn(clock.Today))
        {
            return BnkErrors.Rule("not_active", $"Staff {code} is not active in HR.");
        }

        string branch, roles;
        if (r.Kind == AccessKind.Disable)
        {
            (branch, roles) = (user!.CoreBranchCode, user.Roles);
        }
        else
        {
            var target = await TargetAsync(person, await store.ListAsync<RoleMap>(null, ct), ct);
            var given = r.Roles is { Count: > 0 } ? BnkErrors.Roles(r.Roles) : null;
            if (given is { IsFailure: true })
            {
                return given.Error;
            }

            var b = BnkErrors.Opt(r.CoreBranchCode)?.ToUpperInvariant() ?? target.Branch;
            var ro = given?.Value ?? target.Roles;
            if (b is null || ro is null)
            {
                return BnkErrors.Rule("unmapped", $"Give the branch and roles for {code}: {target.Error}");
            }

            (branch, roles) = (b, ro);
        }

        var request = AccessRequest.Raise(await NumberAsync(ct), r.Kind, AccessReason.Manual, code, person.Name, branch, roles, r.Note, Me);
        if (request.IsFailure)
        {
            return request.Error;
        }

        store.Add(request.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? Dto(request.Value) : BnkErrors.Busy;
    }

    public async Task<IReadOnlyList<AccessRequestDto>> RequestsAsync(AccessStatus? status, string? staffCode, CancellationToken ct) =>
        [.. (await store.ListAsync<AccessRequest>(r => status == null || r.Status == status, ct))
            .Where(r => staffCode is null || r.StaffCode == Norm(staffCode)).OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Number).Take(500).Select(Dto)];

    public Task<Result<AccessRequestDto>> ApproveAsync(string number, CancellationToken ct) => ChangeAsync(number, r => r.Approve(Me), ct);

    public Task<Result<AccessRequestDto>> RejectAsync(string number, RejectAccessRequest body, CancellationToken ct) => ChangeAsync(number, r => r.Reject(Me, body.Reason), ct);

    public Task<Result<AccessRequestDto>> RetryAsync(string number, CancellationToken ct) => ChangeAsync(number, r => r.Retry(), ct);

    /// <summary>Sends approved requests, and failed ones under the attempt limit, to core banking, oldest first.</summary>
    public async Task<Result<AccessProcessDto>> ProcessAsync(CancellationToken ct)
    {
        if (!gateway.Enabled)
        {
            return BnkErrors.GatewayOff;
        }

        var max = options.Value.MaxAttemptsOrDefault();
        var due = (await store.ListAsync<AccessRequest>(r => r.Status == AccessStatus.Approved || (r.Status == AccessStatus.Failed && r.Attempts < max), ct))
            .OrderBy(r => r.Kind == AccessKind.Disable ? 0 : 1).ThenBy(r => r.Number).ToList();
        var (done, failed) = (0, 0);
        foreach (var r in due)
        {
            var user = (await store.ListAsync<CoreUser>(u => u.StaffCode == r.StaffCode, ct)).FirstOrDefault();
            if (r.Kind != AccessKind.Create && user is null)
            {
                r.FailedWith($"Staff {r.StaffCode} has no core user to {r.Kind.ToString().ToLowerInvariant()}.");
                failed++;
            }
            else
            {
                var sent = await gateway.ApplyAsync(new(r.Number, r.Kind, r.StaffCode, r.Name, user?.CoreUserId, r.CoreBranchCode, r.Roles.Split(',')), ct);
                if (sent.IsFailure)
                {
                    r.FailedWith(sent.Error.Message);
                    failed++;
                }
                else
                {
                    r.Succeeded(sent.Value, clock.UtcNow);
                    if (user is null)
                    {
                        store.Add(CoreUser.Register(r.StaffCode, r.Name, sent.Value, r.CoreBranchCode, r.Roles.Split(',')).Value);
                    }
                    else
                    {
                        user.Applied(r.Kind, r.CoreBranchCode, r.Roles, clock.UtcNow);
                    }

                    done++;
                }
            }

            await unitOfWork.SaveChangesAsync(ct);
        }

        return new AccessProcessDto(done, failed, [.. due.Select(Dto)]);
    }

    private async Task<Result<AccessRequestDto>> ChangeAsync(string number, Func<AccessRequest, Result> change, CancellationToken ct)
    {
        if ((await store.ListAsync<AccessRequest>(r => r.Number == Norm(number), ct)).FirstOrDefault() is not { } request)
        {
            return BnkErrors.NotFound("Access request", Norm(number));
        }

        var done = change(request);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(request);
    }

    /// <summary>The core branch (from the department's branch in the org tree, else the default) and the mapped roles.</summary>
    private async Task<(string? Branch, string? Roles, string? Error)> TargetAsync(StaffInfo person, IReadOnlyList<RoleMap> maps, CancellationToken ct)
    {
        if (RoleMap.For(maps, person.JobTitle, person.Department) is not { } map)
        {
            return (null, null, $"No core banking roles for job '{person.JobTitle}'.");
        }

        var branchMaps = await store.ListAsync<BranchMap>(null, ct);
        var unit = string.IsNullOrWhiteSpace(person.Department) ? null : await organisation.FindAsync(Norm(person.Department), ct);
        for (var depth = 0; unit is not null && depth < 10; depth++)
        {
            if (branchMaps.FirstOrDefault(m => m.OrgUnitCode == unit.Code) is { } bm)
            {
                return (bm.CoreBranchCode, map.Roles, null);
            }

            unit = unit.ParentCode is null ? null : await organisation.FindAsync(unit.ParentCode, ct);
        }

        var fallback = BnkErrors.Opt(options.Value.DefaultCoreBranch)?.ToUpperInvariant();
        return fallback is null ? (null, null, $"No core branch for department '{person.Department}' and no default branch.") : (fallback, map.Roles, null);
    }

    private async Task<int> SequenceAsync(CancellationToken ct)
    {
        var prefix = $"AR-{clock.Today:yyMMdd}-";
        return (await store.ListAsync<AccessRequest>(r => r.Number.StartsWith(prefix), ct)).Count;
    }

    private string Number(int n) => $"AR-{clock.Today:yyMMdd}-{n:0000}";

    private async Task<string> NumberAsync(CancellationToken ct) => Number(await SequenceAsync(ct) + 1);

    internal static AccessRequestDto Dto(AccessRequest r) =>
        new(r.Number, r.Kind, r.Reason, r.StaffCode, r.Name, r.CoreBranchCode, r.Roles.Split(','), r.Note, r.Status, r.RequestedBy, r.ApprovedBy, r.Attempts, r.LastError,
            r.CoreUserId, r.CreatedAt, r.CompletedAt);

    private static CoreUserDto Dto(CoreUser u) => new(u.StaffCode, u.Name, u.CoreUserId, u.CoreBranchCode, u.Roles.Split(','), u.Status, u.DisabledAt);
}

/// <summary>Daily GL totals from core banking: import, check the account map, post one balanced journal per business day.</summary>
public sealed class CoreGlService(IBankingRepository store, IBankingUnitOfWork unitOfWork, ICurrentUser currentUser, IPostingService posting)
{
    public async Task<Result<GlBatchDto>> ImportAsync(ImportGlRequest r, CancellationToken ct)
    {
        var batch = CoreGlBatch.Import(r.BusinessDate, [.. (r.Lines ?? []).Select(l => (l.CoreAccount, l.Name, l.Debit, l.Credit))]);
        if (batch.IsFailure)
        {
            return batch.Error;
        }

        store.Add(batch.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? await DtoAsync(batch.Value, ct) : BnkErrors.Exists("GL batch for", r.BusinessDate.ToString("yyyy-MM-dd"));
    }

    public async Task<IReadOnlyList<GlDayDto>> ListAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var mapped = (await store.ListAsync<GlMap>(null, ct)).Select(m => m.CoreAccount).ToHashSet();
        return
        [
            .. (await store.ListAsync<CoreGlBatch>(b => b.BusinessDate >= from && b.BusinessDate <= to, ct)).OrderByDescending(b => b.BusinessDate)
                .Select(b => new GlDayDto(b.BusinessDate, b.Status, b.Debit, b.Credit, b.Lines.Count,
                    b.Status == GlBatchStatus.Posted ? 0 : b.Lines.Select(l => l.CoreAccount).Distinct().Count(a => !mapped.Contains(a)), b.JournalNumber)),
        ];
    }

    /// <summary>Takes away a day that is not posted, so that the right totals can be imported in its place.</summary>
    public async Task<Result> RemoveAsync(DateOnly date, CancellationToken ct)
    {
        if ((await store.ListAsync<CoreGlBatch>(b => b.BusinessDate == date, ct)).FirstOrDefault() is not { } batch)
        {
            return BnkErrors.NotFound("GL batch for", date.ToString("yyyy-MM-dd"));
        }

        if (batch.Status == GlBatchStatus.Posted)
        {
            return BnkErrors.Rule("posted", $"The GL batch for {date:yyyy-MM-dd} is already posted (journal {batch.JournalNumber}).");
        }

        batch.Lines.ToList().ForEach(store.Remove);
        store.Remove(batch);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<GlBatchDto>> GetAsync(DateOnly date, CancellationToken ct) =>
        (await store.ListAsync<CoreGlBatch>(b => b.BusinessDate == date, ct)).FirstOrDefault() is { } b ? await DtoAsync(b, ct) : BnkErrors.NotFound("GL batch for", date.ToString("yyyy-MM-dd"));

    /// <summary>Posts the day as one journal (lines summed per ledger account); refused while a core account has no map. Safe to retry.</summary>
    public async Task<Result<GlBatchDto>> PostAsync(DateOnly date, CancellationToken ct)
    {
        if ((await store.ListAsync<CoreGlBatch>(b => b.BusinessDate == date, ct)).FirstOrDefault() is not { } batch)
        {
            return BnkErrors.NotFound("GL batch for", date.ToString("yyyy-MM-dd"));
        }

        if (batch.Status == GlBatchStatus.Posted)
        {
            return BnkErrors.Rule("posted", $"The GL batch for {date:yyyy-MM-dd} is already posted (journal {batch.JournalNumber}).");
        }

        var maps = (await store.ListAsync<GlMap>(null, ct)).ToDictionary(m => m.CoreAccount, m => m.AccountCode);
        var missing = batch.Lines.Select(l => l.CoreAccount).Where(a => !maps.ContainsKey(a)).Distinct().Order().ToList();
        if (missing.Count > 0)
        {
            return BnkErrors.Rule("unmapped", $"Map these core accounts first: {string.Join(", ", missing.Take(20))}{(missing.Count > 20 ? "..." : string.Empty)}.");
        }

        var lines = batch.Lines.GroupBy(l => maps[l.CoreAccount]).OrderBy(g => g.Key).Select(g =>
        {
            var net = g.Sum(l => l.Debit) - g.Sum(l => l.Credit);
            return new PostingLine(g.Key, net > 0 ? net : 0, net < 0 ? -net : 0, $"Core banking {date:yyyy-MM-dd}");
        }).Where(l => l.Debit + l.Credit != 0).ToList();
        if (lines.Count == 0)
        {
            return BnkErrors.Rule("nothing_to_post", "The mapped totals net to zero on every ledger account.");
        }

        var posted = await posting.PostAsync(new(date, $"CBS-{date:yyyyMMdd}", $"Core banking GL totals {date:yyyy-MM-dd}", lines, "bnk", $"bnk:gl:{date:yyyyMMdd}"), ct);
        if (posted.IsFailure)
        {
            return posted.Error;
        }

        batch.Posted(posted.Value.JournalId, posted.Value.Number, currentUser.UserName ?? string.Empty);
        await unitOfWork.SaveChangesAsync(ct);
        return await DtoAsync(batch, ct);
    }

    private async Task<GlBatchDto> DtoAsync(CoreGlBatch b, CancellationToken ct)
    {
        var maps = (await store.ListAsync<GlMap>(null, ct)).ToDictionary(m => m.CoreAccount, m => m.AccountCode);
        return new(b.BusinessDate, b.Status, b.Debit, b.Credit, b.JournalNumber, b.JournalId, b.PostedBy,
            [.. b.Lines.OrderBy(l => l.CoreAccount).Select(l => new GlLineDto(l.CoreAccount, l.Name, l.Debit, l.Credit, maps.GetValueOrDefault(l.CoreAccount)))]);
    }
}

/// <summary>The names the banking forms offer.</summary>
public sealed class BankingChoicesService(IStaffDirectory staff, IOrganisation organisation, IAccountList accounts, ICoreBankingGateway gateway, ICurrentUser currentUser,
    IClock clock, IOptions<BankingOptions> options)
{
    public async Task<BankingChoicesDto> GetAsync(CancellationToken ct)
    {
        string[] access = ["bnk.access.view", "bnk.access.request", "bnk.setup.manage"];
        var people = access.Any(currentUser.HasPermission) ? await staff.ListAsync(ct) : [];
        return new(options.Value.SystemName, gateway.Enabled, BnkErrors.Opt(options.Value.DefaultCoreBranch)?.ToUpperInvariant(),
            [.. people.OrderBy(p => p.Name).Select(p => new StaffChoiceDto(p.Code, p.Name, p.Department, p.JobTitle, p.IsActiveOn(clock.Today)))],
            [.. (await organisation.ListAsync(ct)).Where(u => u is { IsActive: true, Kind: "Branch" or "Company" }).OrderBy(u => u.Name).Select(u => new BankingChoiceDto(u.Code, u.Name))],
            [.. (await accounts.ListActiveAsync(ct)).Select(a => new BankingAccountDto(a.Code, a.Name, a.Type))]);
    }
}

internal static class BankingOptionsExtensions
{
    public static int MaxAttemptsOrDefault(this BankingOptions o) => o.Gateway.MaxAttempts is > 0 and <= 50 ? o.Gateway.MaxAttempts : 5;
}
