package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.Ids;
import jakarta.persistence.EntityManagerFactory;
import jakarta.persistence.Table;
import java.util.stream.Collectors;
import java.util.concurrent.ConcurrentHashMap;
import java.util.Arrays;
import java.lang.reflect.Field;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Collection;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.Set;
import org.hibernate.engine.spi.SessionFactoryImplementor;
import org.hibernate.event.service.spi.EventListenerRegistry;
import org.hibernate.event.spi.EventType;
import org.hibernate.event.spi.PostDeleteEvent;
import org.hibernate.event.spi.PostDeleteEventListener;
import org.hibernate.event.spi.PostInsertEvent;
import org.hibernate.event.spi.PostInsertEventListener;
import org.hibernate.event.spi.PostUpdateEvent;
import org.hibernate.event.spi.PostUpdateEventListener;
import org.hibernate.persister.entity.EntityPersister;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/**
 * One &lt;schema&gt;.audit_log row per created, changed or deleted {@link AuditableEntity}, in the same transaction, like
 * AuditSaveChangesInterceptor in .NET: entity type = class name, all values for a create or delete, only the changed ones
 * for an update, .NET property names (PascalCase) and enum numbers. Services never write audit rows themselves.
 */
@Component
public class AuditLog implements PostInsertEventListener, PostUpdateEventListener, PostDeleteEventListener {

    private static final Set<String> STAMPS = Set.of("createdBy", "createdAt", "modifiedBy", "modifiedAt");

    /** Per entity: its properties marked {@link NotLogged}. */
    private static final Map<Class<?>, Set<String>> SECRETS = new ConcurrentHashMap<>();

    private final JdbcClient jdbc;

    public AuditLog(JdbcClient jdbc, EntityManagerFactory factory) {
        this.jdbc = jdbc;
        var listeners = factory.unwrap(SessionFactoryImplementor.class).getServiceRegistry().requireService(EventListenerRegistry.class);
        listeners.appendListeners(EventType.POST_INSERT, this);
        listeners.appendListeners(EventType.POST_UPDATE, this);
        listeners.appendListeners(EventType.POST_DELETE, this);
    }

    @Override
    public void onPostInsert(PostInsertEvent event) {
        if (event.getEntity() instanceof AuditableEntity entity) {
            write(entity, "Created", null, snapshot(entity, event.getPersister(), event.getState(), null));
        }
    }

    @Override
    public void onPostUpdate(PostUpdateEvent event) {
        if (event.getEntity() instanceof AuditableEntity entity) {
            var changed = event.getDirtyProperties();
            write(entity, "Modified", event.getOldState() == null ? null : snapshot(null, event.getPersister(), event.getOldState(), changed),
                snapshot(null, event.getPersister(), event.getState(), changed));
        }
    }

    @Override
    public void onPostDelete(PostDeleteEvent event) {
        if (event.getEntity() instanceof AuditableEntity entity) {
            write(entity, "Deleted", snapshot(entity, event.getPersister(), event.getDeletedState(), null), null);
        }
    }

    @Override
    public boolean requiresPostCommitHandling(EntityPersister persister) {
        return false;
    }

    /** Every property, or only those at the given positions. */
    private static Map<String, Object> snapshot(AuditableEntity withId, EntityPersister persister, Object[] state, int[] only) {
        var names = persister.getPropertyNames();
        var values = new LinkedHashMap<String, Object>();
        if (withId != null) {
            values.put("Id", withId.getId());
        }
        for (var n = 0; n < (only == null ? names.length : only.length); n++) {
            var i = only == null ? n : only[n];
            if (!STAMPS.contains(names[i]) && !isSecret(persister.getMappedClass(), names[i]) && !persister.getPropertyTypes()[i].isAssociationType() && !persister.getPropertyTypes()[i].isCollectionType()) {
                values.put(Character.toUpperCase(names[i].charAt(0)) + names[i].substring(1), plain(state[i]));
            }
        }
        return values;
    }

    private static boolean isSecret(Class<?> type, String property) {
        return SECRETS.computeIfAbsent(type, t -> Arrays.stream(t.getDeclaredFields()).filter(f -> f.isAnnotationPresent(NotLogged.class)).map(Field::getName).collect(Collectors.toSet()))
            .contains(property);
    }

    private static Object plain(Object value) {
        return switch (value) {
            case null -> null;
            case com.zen36.sharedkernel.Numbered e -> e.number();
            case Enum<?> e -> e.ordinal();
            case Number n -> n;
            case Collection<?> list -> list;
            case Boolean b -> b;
            case byte[] file -> file.length + " bytes";
            default -> value.toString();
        };
    }

    private void write(AuditableEntity entity, String action, Map<String, Object> oldValues, Map<String, Object> newValues) {
        var schema = entity.getClass().getAnnotation(Table.class).schema();
        jdbc.sql("INSERT INTO " + schema + ".audit_log (id, entity_type, entity_id, action, changed_by, changed_at, old_values, new_values, trace_id)"
                + " VALUES (?, ?, ?, ?, ?, ?, CAST(? AS jsonb), CAST(? AS jsonb), ?)")
            .params(Ids.newId(), entity instanceof AuditNamed named ? named.auditName() : entity.getClass().getSimpleName(), entity.getId(), action, CurrentUser.userName(), OffsetDateTime.now(ZoneOffset.UTC),
                json(oldValues), json(newValues), CurrentUser.traceId())
            .update();
    }

    private static String json(Map<String, Object> values) {
        return values == null || values.isEmpty() ? null : JsonMapper.shared().writeValueAsString(values);
    }
}
