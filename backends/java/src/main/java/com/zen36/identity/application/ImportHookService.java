package com.zen36.identity.application;

import com.zen36.identity.application.IdentityDtos.ImportDeliveryDetailDto;
import com.zen36.identity.application.IdentityDtos.ImportDeliveryDto;
import com.zen36.identity.application.IdentityDtos.ImportHookDto;
import com.zen36.identity.application.IdentityDtos.ImportHookTrialDto;
import com.zen36.identity.application.IdentityDtos.ImportTargetDto;
import com.zen36.identity.application.IdentityDtos.SaveImportHookRequest;
import com.zen36.identity.application.IdentityDtos.TryImportHookRequest;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.ImportDelivery;
import com.zen36.identity.domain.ImportHook;
import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.Error;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;
import java.util.UUID;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;
import tools.jackson.core.JacksonException;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ArrayNode;

/**
 * Webhooks that fill our lists with what other systems send. The delivery is saved before the import and closed after it, each by itself: whatever
 * goes wrong in between, a person can see it and try again. A record that is there already is refused by its list, so trying again never doubles it.
 * As ImportHookService in .NET. Not transactional as a whole, on purpose.
 */
@Service
public class ImportHookService {

    private final Store store;
    private final ConnectedAppService apps;
    private final List<ImportTarget> targets;
    private final ModuleRegistry registry;
    private final TransactionTemplate transaction;

    public ImportHookService(Store store, ConnectedAppService apps, List<ImportTarget> targets, ModuleRegistry registry, PlatformTransactionManager transactions) {
        this.store = store;
        this.apps = apps;
        this.targets = targets;
        this.registry = registry;
        transaction = new TransactionTemplate(transactions);
    }

    public List<ImportTargetDto> targets() { return lists().map(t -> new ImportTargetDto(t.code(), t.permission(), t.fields())).toList(); }

    public List<ImportHookDto> list(UUID appId) {
        apps.get(appId);
        return hooksOf(appId).stream().map(this::dto).toList();
    }

    public ImportHookDto create(UUID appId, SaveImportHookRequest r) {
        var target = allowed(appId, r.target());
        var hook = ImportHook.create(appId, r.name(), target, r.rowsAt(), r.fields(), r.isActive());
        if (hooksOf(appId).size() >= ImportHook.MAX_PER_APP) {
            throw IdentityErrors.HOOK_TOO_MANY.toException();
        }
        transaction.executeWithoutResult(t -> store.add(hook));
        return dto(hook);
    }

    public ImportHookDto change(UUID appId, UUID id, SaveImportHookRequest r) {
        var target = allowed(appId, r.target());
        return transaction.execute(t -> {
            var hook = hook(appId, id);
            hook.change(r.name(), target, r.rowsAt(), r.fields(), r.isActive());
            store.flush();
            return dto(hook);
        });
    }

    public ImportHookTrialDto tryOut(UUID appId, TryImportHookRequest r) {
        apps.get(appId);
        var target = list(r.target());
        need(target);
        var fields = ImportHook.checkFields(target, r.rowsAt(), r.fields());
        var found = HookReader.read(parse(r.sample()), ImportHook.text(r.rowsAt()), fields, target);
        return new ImportHookTrialDto(found.rows(), found.problems().isEmpty() ? importRows(target, true, found.rows()) : found.problems());
    }

    public List<ImportDeliveryDto> deliveries(UUID appId, UUID id, ImportDelivery.Status status) {
        hook(appId, id);
        return (status == null ? store.top(ImportDelivery.class, 200, "select d from ImportDelivery d where d.hookId = ?1 order by d.receivedAt desc", id)
            : store.top(ImportDelivery.class, 200, "select d from ImportDelivery d where d.hookId = ?1 and d.status = ?2 order by d.receivedAt desc", id, status))
            .stream().map(ImportDeliveryDto::of).toList();
    }

    public ImportDeliveryDetailDto delivery(UUID appId, UUID id, UUID deliveryId) {
        var hook = store.find(ImportHook.class, id);
        if (hook == null || !hook.getAppId().equals(appId)) {
            throw IdentityErrors.hookDeliveryNotFound(deliveryId).toException();
        }
        var delivery = known(store.find(ImportDelivery.class, deliveryId), id, deliveryId);
        need(targetOf(hook));
        return new ImportDeliveryDetailDto(ImportDeliveryDto.of(delivery), delivery.getBody());
    }

    /** For the other system. Nobody but the app of the webhook learns that it exists. */
    public ImportDeliveryDto receive(UUID id, String body, String idempotencyKey) {
        var hook = store.find(ImportHook.class, id);
        if (hook == null || !hook.isActive() || !apps.get(hook.getAppId()).signsAs().equals(CurrentUser.userName()) || !registry.isEnabled(targetOf(hook).module())) {
            throw IdentityErrors.hookNotFound(id).toException();
        }
        need(targetOf(hook));
        if (idempotencyKey != null && idempotencyKey.trim().length() > 100) {
            throw IdentityErrors.HOOK_KEY.toException();
        }
        parse(body);
        var delivery = new ImportDelivery(id, ImportDelivery.keyOf(idempotencyKey, body), body, now());
        try {
            transaction.executeWithoutResult(t -> {
                store.add(delivery);
                store.flushOr(IdentityErrors.HOOK_NOT_WAITING);
            });
        } catch (Error.DomainException sentBefore) {
            // Only what was refused, or cut off, is done again.
            var known = store.first(ImportDelivery.class, "select d from ImportDelivery d where d.hookId = ?1 and d.deliveryKey = ?2", id, ImportDelivery.keyOf(idempotencyKey, body));
            return claim(known.getId(), body, null) ? run(hook, known.getId(), body) : ImportDeliveryDto.of(store.find(ImportDelivery.class, known.getId()));
        }
        return run(hook, delivery.getId(), body);
    }

    public ImportDeliveryDto retry(UUID appId, UUID id, UUID deliveryId) {
        var body = delivery(appId, id, deliveryId).body();
        if (body == null || !claim(deliveryId, body, CurrentUser.userName())) {
            throw IdentityErrors.HOOK_NOT_WAITING.toException();
        }
        return run(store.find(ImportHook.class, id), deliveryId, body);
    }

    public ImportDeliveryDto dismiss(UUID appId, UUID id, UUID deliveryId) {
        return transaction.execute(t -> {
            var hook = store.find(ImportHook.class, id);
            var delivery = known(hook == null || !hook.getAppId().equals(appId) ? null : store.lock(ImportDelivery.class, deliveryId), id, deliveryId);
            if (!delivery.waits(now())) {
                throw IdentityErrors.HOOK_NOT_WAITING.toException();
            }
            delivery.dismiss();
            delivery.handledByPerson(CurrentUser.userName(), now());
            return ImportDeliveryDto.of(delivery);
        });
    }

    /** Two at once cannot both work on a delivery. */
    private boolean claim(UUID id, String body, String person) {
        return transaction.execute(t -> {
            var delivery = store.lock(ImportDelivery.class, id);
            if (!delivery.waits(now())) {
                return false;
            }
            delivery.start(body, now());
            if (person != null) {
                delivery.handledByPerson(person, now());
            }
            return true;
        });
    }

    private ImportDeliveryDto run(ImportHook hook, UUID deliveryId, String body) {
        var target = targetOf(hook);
        var found = HookReader.read(parse(body), hook.getRowsAt(), hook.fields(), target);
        var problems = found.problems().isEmpty() ? importRows(target, false, found.rows()) : found.problems();
        return transaction.execute(t -> {
            var delivery = store.lock(ImportDelivery.class, deliveryId);
            delivery.finish(found.rows().size(), problems);
            return ImportDeliveryDto.of(delivery);
        });
    }

    private List<RowImport.Problem> importRows(ImportTarget.Info target, boolean checkOnly, ArrayNode rows) {
        return targets.stream().filter(t -> t.code().equals(target.code())).findFirst().orElseThrow().run(checkOnly, rows).problems();
    }

    /** The list, when the role of the app lets it add records there. */
    private ImportTarget.Info allowed(UUID appId, String code) {
        var app = apps.get(appId);
        var target = list(code);
        if (!app.permissions().contains(target.permission())) {
            throw IdentityErrors.hookNotAllowed(target.permission()).toException();
        }
        return target;
    }

    private Stream<ImportTarget.Info> lists() { return ImportTarget.ALL.stream().filter(t -> registry.isEnabled(t.module())); }

    private ImportTarget.Info list(String code) { return lists().filter(t -> t.code().equals(code)).findFirst().orElseThrow(IdentityErrors.HOOK_INVALID::toException); }

    private static ImportTarget.Info targetOf(ImportHook hook) { return ImportTarget.ALL.stream().filter(t -> t.code().equals(hook.getTarget())).findFirst().orElseThrow(); }

    private static void need(ImportTarget.Info target) {
        if (!CurrentUser.get().has(target.permission())) {
            throw IdentityErrors.HOOK_LIST_FORBIDDEN.toException();
        }
    }

    private List<ImportHook> hooksOf(UUID appId) { return store.list(ImportHook.class, "select h from ImportHook h where h.appId = ?1 order by h.name", appId); }

    private ImportHook hook(UUID appId, UUID id) {
        var hook = store.find(ImportHook.class, id);
        if (hook == null || !hook.getAppId().equals(appId)) {
            throw IdentityErrors.hookNotFound(id).toException();
        }
        return hook;
    }

    private static ImportDelivery known(ImportDelivery delivery, UUID hookId, UUID id) {
        if (delivery == null || !delivery.getHookId().equals(hookId)) {
            throw IdentityErrors.hookDeliveryNotFound(id).toException();
        }
        return delivery;
    }

    private static JsonNode parse(String body) {
        if (body != null && !body.isBlank() && body.length() <= ImportDelivery.MAX_BODY) {
            try {
                return JsonMapper.shared().readTree(body);
            } catch (JacksonException e) {
                // said below
            }
        }
        throw IdentityErrors.HOOK_BODY.toException();
    }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private ImportHookDto dto(ImportHook h) {
        var refused = store.first(Long.class, "select count(d) from ImportDelivery d where d.hookId = ?1 and d.status = ?2", h.getId(), ImportDelivery.Status.Refused);
        return new ImportHookDto(h.getId(), h.getName(), h.getTarget(), h.getRowsAt(), h.fields(), h.isActive(), "/api/v1/hooks/" + h.getId(), refused.intValue(),
            h.getCreatedBy(), h.getCreatedAt());
    }
}
