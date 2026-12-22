package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Map;
import com.zen36.sharedkernel.Ids;
import java.util.UUID;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/**
 * Writes &lt;schema&gt;.audit_log rows in the same transaction as the change, like the .NET interceptor: entity type = class
 * name, action Created/Modified/Deleted, old and new values as JSON with the .NET property names (PascalCase).
 */
@Component
public class AuditLog {

    private final JdbcClient jdbc;

    public AuditLog(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    public void created(String schema, Object entity, UUID id, Map<String, Object> values) {
        write(schema, entity, id, "Created", null, values);
    }

    public void modified(String schema, Object entity, UUID id, Map<String, Object> oldValues, Map<String, Object> newValues) {
        write(schema, entity, id, "Modified", oldValues, newValues);
    }

    private void write(String schema, Object entity, UUID id, String action, Map<String, Object> oldValues, Map<String, Object> newValues) {
        jdbc.sql("INSERT INTO " + schema + ".audit_log (id, entity_type, entity_id, action, changed_by, changed_at, old_values, new_values, trace_id)"
                + " VALUES (?, ?, ?, ?, ?, ?, CAST(? AS jsonb), CAST(? AS jsonb), ?)")
            .params(Ids.newId(), entity.getClass().getSimpleName(), id, action, CurrentUser.userName(), OffsetDateTime.now(ZoneOffset.UTC),
                json(oldValues), json(newValues), CurrentUser.traceId())
            .update();
    }

    private static String json(Map<String, Object> values) {
        return values == null || values.isEmpty() ? null : JsonMapper.shared().writeValueAsString(values);
    }
}
