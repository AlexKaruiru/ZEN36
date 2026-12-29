package com.zen36.infrastructure.notifications;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * Every record with approval that was saved since a moment, as it is now, read from each module's audit log. That is written in the
 * transaction of the change itself, by either backend, so nothing is missed and nothing is told that was rolled back.
 */
@Component
public class ApprovalChanges {

    /** record is null when it is deleted. key: the same for every change of one record. */
    public record Change<T extends ApprovableEntity>(ApprovalNotice<T> notice, String key, T record) {
        public boolean isWaiting() { return record != null && notice.isWaiting(record); }
        public String number() { return notice.number().apply(record); }
        public String recordType() { return notice.recordType().apply(record); }
        public String path() { return notice.pathOf(record); }
    }

    private final Store store;
    private final JdbcClient jdbc;
    private final List<ModuleParts> modules;
    private final ModuleRegistry registry;

    ApprovalChanges(Store store, JdbcClient jdbc, List<ModuleParts> modules, ModuleRegistry registry) {
        this.store = store;
        this.jdbc = jdbc;
        this.modules = modules;
        this.registry = registry;
    }

    public List<Change<?>> since(OffsetDateTime since) {
        var changes = new ArrayList<Change<?>>();
        for (var module : modules) {
            var known = registry.enabled().stream().filter(m -> m.code().equals(module.code())).findFirst();
            if (known.isEmpty()) {
                continue;
            }
            for (var notice : module.approvalNotices()) {
                jdbc.sql("SELECT DISTINCT entity_id FROM " + known.get().dbSchema() + ".audit_log WHERE changed_at >= ? AND entity_type = ?")
                    .params(since, notice.auditName()).query(UUID.class).list().forEach(id -> changes.add(change(notice, id)));
            }
        }
        return changes;
    }

    private <T extends ApprovableEntity> Change<T> change(ApprovalNotice<T> notice, UUID id) {
        return new Change<>(notice, notice.auditName() + ":" + id, store.first(notice.entity(), "select e from " + notice.entity().getSimpleName() + " e where e.id = ?1", id));
    }
}
