package com.zen36.identity.domain;

import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Table;
import java.util.HashSet;
import java.util.List;
import java.util.Objects;
import java.util.UUID;
import java.util.stream.Stream;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;
import tools.jackson.core.type.TypeReference;
import tools.jackson.databind.json.JsonMapper;

/** Takes what another system sends in its own words into one of our lists. It is part of a connected app: only its keys work. As ImportHook in .NET. */
@Entity
@Table(name = "import_hooks", schema = "iam")
public class ImportHook extends AuditableEntity {

    public static final int MAX_PER_APP = 50;
    private static final int MAX_PATH = 200;

    /**
     * @param from  where it is in a record: names and list places with dots between them
     * @param value used when nothing is found there
     */
    public record Field(String field, String from, String value) { }

    @Column(name = "app_id", nullable = false)
    private UUID appId;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    /** Code in contracts/imports.json. */
    @Column(name = "target", nullable = false, length = 30)
    private String target;

    /** Null: the whole body. */
    @Column(name = "rows_at", length = 200)
    private String rowsAt;

    @JdbcTypeCode(SqlTypes.JSON)
    @Column(name = "fields", nullable = false)
    private String fieldsJson;

    @Column(name = "is_active", nullable = false)
    private boolean active;

    protected ImportHook() { }

    public static ImportHook create(UUID appId, String name, ImportTarget.Info target, String rowsAt, List<Field> fields, boolean active) {
        var hook = new ImportHook();
        hook.appId = appId;
        hook.target = target.code();
        hook.change(name, target, rowsAt, fields, active);
        return hook;
    }

    public void change(String newName, ImportTarget.Info list, String newRowsAt, List<Field> fields, boolean isActive) {
        if (!Texts.required(newName, 100) || !list.code().equals(target)) {
            throw IdentityErrors.HOOK_INVALID.toException();
        }
        fieldsJson = JsonMapper.shared().writeValueAsString(checkFields(list, newRowsAt, fields));
        name = newName.trim();
        rowsAt = text(newRowsAt);
        active = isActive;
    }

    /** Known fields, each once, each with a place or a value, and none missing that the list needs. */
    public static List<Field> checkFields(ImportTarget.Info list, String rowsAt, List<Field> fields) {
        var used = (fields == null ? List.<Field>of() : fields).stream().map(f -> new Field(f.field() == null ? "" : f.field(), text(f.from()), text(f.value())))
            .filter(f -> f.from() != null || f.value() != null).toList();
        var seen = new HashSet<String>();
        for (var f : used) {
            if (list.fields().stream().noneMatch(t -> t.name().equals(f.field()))) {
                throw IdentityErrors.hookField("The list has no field " + f.field() + ".").toException();
            }
        }
        for (var f : used) {
            if (!seen.add(f.field())) {
                throw IdentityErrors.hookField(f.field() + " is there twice.").toException();
            }
        }
        Stream.concat(used.stream().map(Field::from), Stream.of(rowsAt == null ? "" : rowsAt.trim()).filter(p -> !p.isEmpty())).filter(Objects::nonNull)
            .filter(p -> p.length() > MAX_PATH || List.of(p.split("\\.", -1)).contains("")).findFirst().ifPresent(p -> {
                throw IdentityErrors.hookField(p.substring(0, Math.min(p.length(), MAX_PATH)) + " is not a place such as customer.name.").toException();
            });
        for (var f : used) {
            if (f.value() != null && f.value().length() > MAX_PATH) {
                throw IdentityErrors.hookField("The value for " + f.field() + " is longer than " + MAX_PATH + " characters.").toException();
            }
        }
        for (var t : list.fields()) {
            if (t.required() && !seen.contains(t.name())) {
                throw IdentityErrors.hookField(t.name() + " needs a place or a value.").toException();
            }
        }
        return used;
    }

    public static String text(String value) { return value == null || value.isBlank() ? null : value.trim(); }

    public UUID getAppId() { return appId; }
    public String getName() { return name; }
    public String getTarget() { return target; }
    public String getRowsAt() { return rowsAt; }
    public List<Field> fields() { return JsonMapper.shared().readValue(fieldsJson, new TypeReference<List<Field>>() { }); }
    public boolean isActive() { return active; }
}
