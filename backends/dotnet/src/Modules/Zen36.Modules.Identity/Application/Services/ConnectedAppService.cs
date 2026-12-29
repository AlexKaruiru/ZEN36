using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Identity.Application.Services;

public interface IAppStore
{
    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<ConnectedApp>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<ConnectedApp?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Tracked, newest first.</summary>
    Task<IReadOnlyList<AppKey>> KeysAsync(IReadOnlyCollection<Guid> appIds, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<AppKey?> FindKeyAsync(string prefix, CancellationToken cancellationToken);

    void Add(ConnectedApp app);

    void Add(AppKey key);
}

/// <summary>Calls per app in the current minute, on this server. Also keeps the log from filling up with the same refusal.</summary>
// Not yet: one count over several servers.
public sealed class AppCallCounter
{
    private readonly ConcurrentDictionary<string, (long Minute, int Count)> _counts = new();

    /// <summary>How many in this minute, this one included.</summary>
    public int Next(string what, DateTimeOffset now)
    {
        var minute = now.ToUnixTimeSeconds() / 60;
        return _counts.AddOrUpdate(what, (minute, 1), (_, c) => c.Minute == minute ? (minute, c.Count + 1) : (minute, 1)).Count;
    }
}

/// <summary>Outside systems with a key of their own: who they are, what they may do, their keys, and the check of every call.</summary>
public sealed class ConnectedAppService(
    IAppStore apps, IIdentityRepository store, IIdentityUnitOfWork unitOfWork, ModuleRegistry registry, ICurrentUser currentUser, IClock clock,
    IApprovalPolicy approvals, AppCallCounter counter) : IAppKeySource
{
    private static readonly AppKeyAnswer Invalid = AppKeyAnswer.Refused(StatusCodes.Status401Unauthorized, "iam.app_key_invalid", "The key is wrong, expired or withdrawn, or the app is switched off.");

    public async Task<IReadOnlyList<ConnectedAppDto>> ListAsync(CancellationToken ct) => await DtosAsync(await apps.ListAsync(ct), ct);

    public async Task<Result<ConnectedAppDto>> GetAsync(Guid id, CancellationToken ct) =>
        await apps.GetAsync(id, ct) is { } app ? await DtoAsync(app, ct) : AppErrors.NotFound(id);

    public async Task<Result<ConnectedAppDto>> CreateAsync(CreateConnectedAppRequest r, CancellationToken ct)
    {
        var code = (r.RoleCode ?? string.Empty).Trim().ToUpperInvariant();
        var found = (await store.FindRolesAsync([code], ct)).SingleOrDefault(x => x.ActivatedAt is not null);
        if (found is null || await store.GetRoleAsync(found.Id, false, ct) is not { } role)
        {
            return IdentityErrors.RoleNotFound(code);
        }

        var created = ConnectedApp.Create(r.Code, r.Name, r.Contact, role, r.RequestsPerMinute, r.AllowedAddresses);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var app = created.Value;
        app.ApplyApprovalPolicy(approvals, ConnectedApp.RecordType, currentUser, clock.UtcNow);
        apps.Add(app);
        return await unitOfWork.TrySaveChangesAsync(ct) ? await DtoAsync(app, ct) : AppErrors.Exists(app.Code);
    }

    public Task<Result<ConnectedAppDto>> ChangeAsync(Guid id, ChangeConnectedAppRequest r, CancellationToken ct) =>
        WithAppAsync(id, app => app.Change(r.Name, r.Contact, r.RequestsPerMinute, r.AllowedAddresses), ct);

    public Task<Result<ConnectedAppDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? r, CancellationToken ct) =>
        WithAppAsync(id, app => app.Approve(currentUser, r?.Remarks, clock.UtcNow), ct);

    public Task<Result<ConnectedAppDto>> RejectAsync(Guid id, ApprovalDecisionRequest? r, CancellationToken ct) =>
        WithAppAsync(id, app => app.Reject(currentUser, r?.Remarks, clock.UtcNow), ct);

    public Task<Result<ConnectedAppDto>> SetActiveAsync(Guid id, bool active, CancellationToken ct) =>
        WithAppAsync(id, app =>
        {
            app.SetActive(active);
            return Result.Success();
        }, ct);

    public Task<Result<NewAppKeyDto>> CreateKeyAsync(Guid id, int validDays, string? ip, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<NewAppKeyDto>(async token =>
        {
            await unitOfWork.LockAsync<ConnectedApp>([id], token);
            if (await apps.GetAsync(id, token) is not { } app)
            {
                return AppErrors.NotFound(id);
            }

            var now = clock.UtcNow;
            if (validDays is < 1 or > 730)
            {
                return AppErrors.ValidDays;
            }

            if (app.Status != ApprovalStatus.Approved)
            {
                return AppErrors.NotApproved;
            }

            if ((await apps.KeysAsync([id], token)).Count(k => k.Works(now)) >= ConnectedApp.MaxLiveKeys)
            {
                return AppErrors.TooManyKeys;
            }

            var (row, key) = AppKey.Create(id, currentUser.UserName!, validDays, now);
            apps.Add(row);
            store.Add(new SecurityEvent(SecurityEventKind.AppKeyCreated, null, app.SignsAs, currentUser.UserName, ip, $"{row.Prefix}, {validDays} days", now));
            await unitOfWork.SaveChangesAsync(token);
            return new NewAppKeyDto(key, await DtoAsync(app, token));
        }, ct);

    public Task<Result<ConnectedAppDto>> RevokeKeyAsync(Guid id, Guid keyId, string? ip, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<ConnectedAppDto>(async token =>
        {
            await unitOfWork.LockAsync<ConnectedApp>([id], token);
            if (await apps.GetAsync(id, token) is not { } app)
            {
                return AppErrors.NotFound(id);
            }

            if ((await apps.KeysAsync([id], token)).FirstOrDefault(k => k.Id == keyId) is not { } key)
            {
                return AppErrors.KeyNotFound(keyId);
            }

            if (key.RevokedAt is null)
            {
                key.Revoke(currentUser.UserName!, clock.UtcNow);
                store.Add(new SecurityEvent(SecurityEventKind.AppKeyRevoked, null, app.SignsAs, currentUser.UserName, ip, key.Prefix, clock.UtcNow));
                await unitOfWork.SaveChangesAsync(token);
            }

            return await DtoAsync(app, token);
        }, ct);

    public async Task<AppKeyAnswer> CheckAsync(string key, string? address, CancellationToken ct)
    {
        if (AppKey.PrefixOf(key) is not { } prefix || await apps.FindKeyAsync(prefix, ct) is not { } row
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(row.KeyHash), Encoding.ASCII.GetBytes(AppKey.Hash(key))))
        {
            return Invalid;
        }

        var now = clock.UtcNow;
        if (await apps.GetAsync(row.AppId, ct) is not { } app)
        {
            return Invalid;
        }

        if (!row.Works(now) || !app.MayCall)
        {
            return await RefuseAsync(app, Invalid, row.RevokedAt is not null ? "Key withdrawn" : now >= row.ExpiresAt ? "Key expired" : "App switched off", address, now, ct);
        }

        if (!app.MayCallFrom(address))
        {
            return await RefuseAsync(
                app, AppKeyAnswer.Refused(StatusCodes.Status403Forbidden, "iam.app_address", "This app may not call from this address."), "Address not allowed", address, now, ct);
        }

        if (counter.Next(app.SignsAs, now) > app.RequestsPerMinute)
        {
            var wait = 60 - (int)(now.ToUnixTimeSeconds() % 60);
            return await RefuseAsync(
                app, AppKeyAnswer.Refused(StatusCodes.Status429TooManyRequests, "iam.app_too_many", $"At most {app.RequestsPerMinute} requests a minute. Try again in {wait} seconds.", wait),
                "Over its limit", address, now, ct);
        }

        if (row.Used(address, now))
        {
            await unitOfWork.SaveChangesAsync(ct);
        }

        var role = await store.GetRoleAsync(app.RoleId, false, ct);
        return new AppKeyAnswer(app.SignsAs, Allowed(role));
    }

    /// <summary>The same refusal is written once a minute at most.</summary>
    private async Task<AppKeyAnswer> RefuseAsync(ConnectedApp app, AppKeyAnswer answer, string why, string? address, DateTimeOffset now, CancellationToken ct)
    {
        if (counter.Next($"{app.SignsAs} {why} {address}", now) == 1)
        {
            store.Add(new SecurityEvent(SecurityEventKind.AppRefused, null, app.SignsAs, null, address, why, now));
            await unitOfWork.SaveChangesAsync(ct);
        }

        return answer;
    }

    private List<string> Allowed(Role? role) =>
        role is not { ActivatedAt: not null, IsDeleted: false } ? []
        : role.ActivePermissions.Where(p => !ConnectedApp.IsForPeople(p) && (registry.Permissions.Contains(p) || p.StartsWith(Supervision.Prefix, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal).ToList();

    private Task<Result<ConnectedAppDto>> WithAppAsync(Guid id, Func<ConnectedApp, Result> action, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<ConnectedAppDto>(async token =>
        {
            await unitOfWork.LockAsync<ConnectedApp>([id], token);
            if (await apps.GetAsync(id, token) is not { } app)
            {
                return AppErrors.NotFound(id);
            }

            var done = action(app);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(token);
            return await DtoAsync(app, token);
        }, ct);

    private async Task<ConnectedAppDto> DtoAsync(ConnectedApp app, CancellationToken ct) => (await DtosAsync([app], ct))[0];

    private async Task<List<ConnectedAppDto>> DtosAsync(IReadOnlyList<ConnectedApp> list, CancellationToken ct)
    {
        var roles = (await store.GetRolesAsync(list.Select(a => a.RoleId).Distinct().ToList(), ct)).ToDictionary(r => r.Id);
        var keys = (await apps.KeysAsync(list.Select(a => a.Id).ToList(), ct)).ToLookup(k => k.AppId);
        var now = clock.UtcNow;
        return list.Select(a =>
        {
            var role = roles.GetValueOrDefault(a.RoleId);
            return new ConnectedAppDto(
                a.Id, a.Code, a.Name, a.Contact, a.SignsAs, role?.Code ?? string.Empty, role?.Name ?? string.Empty, Allowed(role),
                role?.ActivePermissions.Where(ConnectedApp.IsForPeople).Order(StringComparer.Ordinal).ToList() ?? [], a.RequestsPerMinute, a.Addresses, !a.IsDisabled,
                keys[a.Id].Select(k => new AppKeyDto(k.Id, k.Prefix, k.CreatedBy, k.CreatedAt, k.ExpiresAt, k.RevokedBy, k.RevokedAt, k.LastUsedAt, k.LastAddress, k.Works(now))).ToList(),
                a.Status, a.CreatedBy, a.CreatedAt, a.VerifiedBy, a.VerifiedAt, a.VerifierRemarks, a.Maker);
        }).ToList();
    }
}
