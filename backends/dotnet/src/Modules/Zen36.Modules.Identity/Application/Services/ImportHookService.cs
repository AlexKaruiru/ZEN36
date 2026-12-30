using System.Text.Json;
using System.Text.Json.Nodes;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Modules.Identity.Application.Dtos;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

public interface IHookStore
{
    /// <summary>By name.</summary>
    Task<IReadOnlyList<ImportHook>> ListAsync(Guid appId, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<ImportHook?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Refused deliveries per webhook.</summary>
    Task<IReadOnlyDictionary<Guid, int>> RefusedAsync(IReadOnlyCollection<Guid> hookIds, CancellationToken cancellationToken);

    /// <summary>Newest first, at most 200.</summary>
    Task<IReadOnlyList<ImportDelivery>> DeliveriesAsync(Guid hookId, ImportDeliveryStatus? status, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<ImportDelivery?> DeliveryAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid?> DeliveryIdAsync(Guid hookId, string deliveryKey, CancellationToken cancellationToken);

    void Add(ImportHook hook);

    void Add(ImportDelivery delivery);
}

/// <summary>
/// Webhooks that fill our lists with what other systems send. The delivery is saved before the import and closed after it, each by itself: whatever
/// goes wrong in between, a person can see it and try again. A record that is there already is refused by its list, so trying again never doubles it.
/// </summary>
public sealed class ImportHookService(
    IHookStore hooks, ConnectedAppService apps, IIdentityUnitOfWork unitOfWork, IEnumerable<IImportTarget> targets, ModuleRegistry registry, ICurrentUser currentUser, IClock clock)
{
    private IEnumerable<ImportTargetInfo> Lists => ImportTargetInfo.All.Where(t => registry.IsEnabled(t.Module));

    public IReadOnlyList<ImportTargetDto> Targets() => [.. Lists.Select(t => new ImportTargetDto(t.Code, t.Permission, t.Fields))];

    public async Task<Result<IReadOnlyList<ImportHookDto>>> ListAsync(Guid appId, CancellationToken ct)
    {
        var app = await apps.GetAsync(appId, ct);
        if (app.IsFailure)
        {
            return app.Error;
        }

        var list = await hooks.ListAsync(appId, ct);
        var refused = await hooks.RefusedAsync([.. list.Select(h => h.Id)], ct);
        return list.Select(h => Dto(h, refused.GetValueOrDefault(h.Id))).ToList();
    }

    public async Task<Result<ImportHookDto>> CreateAsync(Guid appId, SaveImportHookRequest r, CancellationToken ct)
    {
        var target = await AllowedAsync(appId, r.Target, ct);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var created = ImportHook.Create(appId, r.Name, target.Value, r.RowsAt, r.Fields, r.IsActive);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if ((await hooks.ListAsync(appId, ct)).Count >= ImportHook.MaxPerApp)
        {
            return HookErrors.TooMany;
        }

        hooks.Add(created.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return Dto(created.Value, 0);
    }

    public async Task<Result<ImportHookDto>> ChangeAsync(Guid appId, Guid id, SaveImportHookRequest r, CancellationToken ct)
    {
        var target = await AllowedAsync(appId, r.Target, ct);
        if (target.IsFailure)
        {
            return target.Error;
        }

        if (await HookAsync(appId, id, ct) is not { } hook)
        {
            return HookErrors.NotFound(id);
        }

        var changed = hook.Change(r.Name, target.Value, r.RowsAt, r.Fields, r.IsActive);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(hook, (await hooks.RefusedAsync([id], ct)).GetValueOrDefault(id));
    }

    public async Task<Result<ImportHookTrialDto>> TryAsync(Guid appId, TryImportHookRequest r, CancellationToken ct)
    {
        var app = await apps.GetAsync(appId, ct);
        if (app.IsFailure)
        {
            return app.Error;
        }

        if (Lists.FirstOrDefault(t => t.Code == r.Target) is not { } target)
        {
            return HookErrors.Invalid;
        }

        if (!currentUser.HasPermission(target.Permission))
        {
            return HookErrors.ListForbidden;
        }

        var fields = ImportHook.CheckFields(target, r.RowsAt, r.Fields);
        if (fields.IsFailure)
        {
            return fields.Error;
        }

        if (Parse(r.Sample) is not { } sample)
        {
            return HookErrors.Body;
        }

        var (rows, problems) = HookReader.Read(sample, string.IsNullOrWhiteSpace(r.RowsAt) ? null : r.RowsAt.Trim(), fields.Value, target);
        return new ImportHookTrialDto(rows, problems.Count > 0 ? problems : await ImportAsync(target, true, rows, ct));
    }

    public async Task<Result<IReadOnlyList<ImportDeliveryDto>>> DeliveriesAsync(Guid appId, Guid id, ImportDeliveryStatus? status, CancellationToken ct) =>
        await HookAsync(appId, id, ct) is null ? HookErrors.NotFound(id) : (await hooks.DeliveriesAsync(id, status, ct)).Select(Dto).ToList();

    public async Task<Result<ImportDeliveryDetailDto>> DeliveryAsync(Guid appId, Guid id, Guid deliveryId, CancellationToken ct)
    {
        if (await HookAsync(appId, id, ct) is not { } hook || await hooks.DeliveryAsync(deliveryId, ct) is not { } delivery || delivery.HookId != id)
        {
            return HookErrors.DeliveryNotFound(deliveryId);
        }

        return currentUser.HasPermission(TargetOf(hook).Permission) ? new ImportDeliveryDetailDto(Dto(delivery), delivery.Body) : HookErrors.ListForbidden;
    }

    /// <summary>For the other system. Nobody but the app of the webhook learns that it exists.</summary>
    public async Task<Result<ImportDeliveryDto>> ReceiveAsync(Guid id, string body, string? idempotencyKey, CancellationToken ct)
    {
        if (await hooks.GetAsync(id, ct) is not { IsActive: true } hook || await apps.GetAsync(hook.AppId, ct) is not { IsSuccess: true } app || app.Value.SignsAs != currentUser.UserName
            || !registry.IsEnabled(TargetOf(hook).Module))
        {
            return HookErrors.NotFound(id);
        }

        if (!currentUser.HasPermission(TargetOf(hook).Permission))
        {
            return HookErrors.ListForbidden;
        }

        if (idempotencyKey?.Trim().Length > 100)
        {
            return HookErrors.Key;
        }

        if (Parse(body) is null)
        {
            return HookErrors.Body;
        }

        var now = clock.UtcNow;
        var delivery = new ImportDelivery(id, ImportDelivery.KeyOf(idempotencyKey, body), body, now);
        hooks.Add(delivery);
        if (await unitOfWork.TrySaveChangesAsync(ct))
        {
            return await RunAsync(hook, delivery, ct);
        }

        // Sent before: only what was refused, or cut off, is done again.
        var known = (await hooks.DeliveryIdAsync(id, delivery.DeliveryKey, ct))!.Value;
        var claimed = await ClaimAsync(known, body, null, ct);
        return claimed.IsSuccess ? await RunAsync(hook, claimed.Value, ct) : Dto((await hooks.DeliveryAsync(known, ct))!);
    }

    public async Task<Result<ImportDeliveryDto>> RetryAsync(Guid appId, Guid id, Guid deliveryId, CancellationToken ct)
    {
        var known = await DeliveryAsync(appId, id, deliveryId, ct);
        if (known.IsFailure)
        {
            return known.Error;
        }

        if (known.Value.Body is not { } body)
        {
            return HookErrors.NotWaiting;
        }

        var claimed = await ClaimAsync(deliveryId, body, currentUser.UserName, ct);
        return claimed.IsFailure ? claimed.Error : await RunAsync((await hooks.GetAsync(id, ct))!, claimed.Value, ct);
    }

    public async Task<Result<ImportDeliveryDto>> DismissAsync(Guid appId, Guid id, Guid deliveryId, CancellationToken ct)
    {
        if (await HookAsync(appId, id, ct) is null)
        {
            return HookErrors.DeliveryNotFound(deliveryId);
        }

        return await unitOfWork.InTransactionAsync<ImportDeliveryDto>(async token =>
        {
            await unitOfWork.LockAsync<ImportDelivery>([deliveryId], token);
            if (await hooks.DeliveryAsync(deliveryId, token) is not { } delivery || delivery.HookId != id)
            {
                return HookErrors.DeliveryNotFound(deliveryId);
            }

            if (!delivery.Waits(clock.UtcNow))
            {
                return HookErrors.NotWaiting;
            }

            delivery.Dismiss();
            delivery.HandledByPerson(currentUser.UserName!, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(token);
            return Dto(delivery);
        }, ct);
    }

    /// <summary>Two at once cannot both work on a delivery.</summary>
    private Task<Result<ImportDelivery>> ClaimAsync(Guid id, string body, string? person, CancellationToken ct) =>
        unitOfWork.InTransactionAsync<ImportDelivery>(async token =>
        {
            await unitOfWork.LockAsync<ImportDelivery>([id], token);
            var delivery = (await hooks.DeliveryAsync(id, token))!;
            var now = clock.UtcNow;
            if (!delivery.Waits(now))
            {
                return HookErrors.NotWaiting;
            }

            delivery.Start(body, now);
            if (person is not null)
            {
                delivery.HandledByPerson(person, now);
            }

            await unitOfWork.SaveChangesAsync(token);
            return delivery;
        }, ct);

    private async Task<ImportDeliveryDto> RunAsync(ImportHook hook, ImportDelivery delivery, CancellationToken ct)
    {
        var target = TargetOf(hook);
        var (rows, problems) = HookReader.Read(Parse(delivery.Body!)!.Value, hook.RowsAt, hook.Fields, target);
        delivery.Finish(rows.Count, problems.Count > 0 ? problems : await ImportAsync(target, false, rows, ct));
        await unitOfWork.SaveChangesAsync(CancellationToken.None); // the records are in: a caller that hangs up must not leave the delivery open
        return Dto(delivery);
    }

    private async Task<IReadOnlyList<ImportProblem>> ImportAsync(ImportTargetInfo target, bool checkOnly, JsonArray rows, CancellationToken ct)
    {
        var done = await targets.Single(t => t.Code == target.Code).RunAsync(checkOnly, rows, ct);
        return done.IsSuccess ? done.Value.Problems : [new ImportProblem(1, done.Error.Code, done.Error.Message)];
    }

    /// <summary>The list, when the role of the app lets it add records there.</summary>
    private async Task<Result<ImportTargetInfo>> AllowedAsync(Guid appId, string? code, CancellationToken ct)
    {
        var app = await apps.GetAsync(appId, ct);
        if (app.IsFailure)
        {
            return app.Error;
        }

        if (Lists.FirstOrDefault(t => t.Code == code) is not { } target)
        {
            return HookErrors.Invalid;
        }

        return app.Value.Permissions.Contains(target.Permission) ? target : HookErrors.NotAllowed(target.Permission);
    }

    private async Task<ImportHook?> HookAsync(Guid appId, Guid id, CancellationToken ct) => await hooks.GetAsync(id, ct) is { } hook && hook.AppId == appId ? hook : null;

    private static ImportTargetInfo TargetOf(ImportHook hook) => ImportTargetInfo.All.Single(t => t.Code == hook.Target);

    private static JsonElement? Parse(string? body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > ImportDelivery.MaxBody)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ImportHookDto Dto(ImportHook h, int refused) =>
        new(h.Id, h.Name, h.Target, h.RowsAt, h.Fields, h.IsActive, $"/{ApiRoutes.Prefix}/hooks/{h.Id}", refused, h.CreatedBy, h.CreatedAt);

    private static ImportDeliveryDto Dto(ImportDelivery d) => new(d.Id, d.ReceivedAt, d.Status, d.Rows, d.Problems, d.Tries, d.HandledBy, d.HandledAt);
}
