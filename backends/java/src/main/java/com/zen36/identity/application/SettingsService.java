package com.zen36.identity.application;

import com.zen36.identity.application.IdentityDtos.ApprovalDecisionRequest;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.SettingChange;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.modularity.ModuleRegistry;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.SettingChoices;
import com.zen36.infrastructure.settings.SettingChoices.Choice;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingKind;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

/** The settings the switched-on modules let a client change: what applies, entering changes, approving them. */
@Service
public class SettingsService {

    /** value: what applies now; null = not set. fileValue: what "back to standard" returns to. choices: for Account the account types that fit. */
    public record SettingDto(String key, String module, SettingKind kind, String value, String fileValue, boolean isChanged, Integer min, Integer max, List<String> choices,
                             boolean required, String changedBy, OffsetDateTime changedAt, SettingChangeDto waiting) { }

    /** newValue: null = back to what the settings file says. */
    public record SettingChangeDto(UUID id, String key, String oldValue, String newValue, ApprovalStatus status, String maker, OffsetDateTime createdAt, String verifiedBy,
                                   OffsetDateTime verifiedAt, String remarks) { }

    /** needsApproval: a change by this user waits for a second person. */
    public record SettingsDto(List<SettingDto> settings, boolean needsApproval, List<Choice> accounts, List<Choice> currencies, List<Choice> warehouses) { }

    public record SettingValue(String key, String value) { }

    public record ChangeSettingsRequest(List<SettingValue> changes) { }

    private static final Logger LOG = LoggerFactory.getLogger(SettingsService.class);
    private static final int HISTORY_ROWS = 200;

    private final Store store;
    private final ApprovalPolicy approvals;
    private final SettingOverrides overrides;
    private final TransactionTemplate transaction;
    private final Map<SettingKind, SettingChoices> choices;
    private final Map<String, SettingDefinition> definitions = new java.util.LinkedHashMap<>();
    private final Map<String, String> moduleOf = new HashMap<>();

    SettingsService(Store store, ApprovalPolicy approvals, SettingOverrides overrides, PlatformTransactionManager transactions, List<SettingChoices> choices, List<ModuleParts> modules,
                    ModuleRegistry registry) {
        this.store = store;
        this.approvals = approvals;
        this.overrides = overrides;
        this.transaction = new TransactionTemplate(transactions);
        this.choices = choices.stream().collect(Collectors.toMap(SettingChoices::kind, c -> c));
        registry.enabled().forEach(m -> modules.stream().filter(p -> p.code().equals(m.code())).flatMap(p -> p.settings().stream()).forEach(d -> {
            definitions.put(d.key().toLowerCase(), d);
            moduleOf.put(d.key(), m.code());
        }));
    }

    public SettingsDto get() { return transaction.execute(t -> read()); }

    public List<SettingChangeDto> history(String key) {
        return transaction.execute(t -> (key == null || key.isBlank()
            ? store.top(SettingChange.class, HISTORY_ROWS, "select c from SettingChange c order by c.createdAt desc, c.key")
            : store.top(SettingChange.class, HISTORY_ROWS, "select c from SettingChange c where c.key = ?1 order by c.createdAt desc", key.trim())).stream().map(SettingsService::dto).toList());
    }

    /** All or none. Entering what applies already takes back a change that waits. */
    public SettingsDto change(ChangeSettingsRequest request) {
        var changes = request.changes() == null ? List.<SettingValue>of() : request.changes();
        if (changes.isEmpty() || changes.stream().map(c -> String.valueOf(c.key()).trim().toLowerCase()).distinct().count() != changes.size()) {
            throw IdentityErrors.SETTINGS_EMPTY.toException();
        }
        transaction.executeWithoutResult(t -> {
            var applied = applied();
            var waiting = waiting();
            for (var c : changes) {
                enter(c, applied, waiting);
            }
            store.flushOr(IdentityErrors.SETTINGS_BUSY);
        });
        load();
        return get();
    }

    private void enter(SettingValue change, Map<String, SettingChange> applied, Map<String, SettingChange> waiting) {
        var setting = find(change.key());
        var file = orEmpty(fileValue(setting));
        var value = change.value() == null ? file : check(setting, change.value());
        var known = applied.get(setting.key());
        var now = known != null && known.getNewValue() != null ? known.getNewValue() : file;
        var pending = waiting.get(setting.key());
        if (value.equals(now)) {
            if (pending != null) {
                pending.withdraw();
            }
            return;
        }
        var target = value.equals(file) ? null : value;
        if (pending == null) {
            pending = new SettingChange(setting.key(), blank(now), target);
            approvals.apply(pending, SettingChange.RECORD_TYPE);
            store.add(pending);
        } else {
            pending.revise(blank(now), target);
            store.flush(); // before it can be approved by policy
            approvals.apply(pending, SettingChange.RECORD_TYPE);
        }
    }

    public SettingChangeDto decide(UUID id, boolean approve, ApprovalDecisionRequest decision) {
        var remarks = decision == null ? null : decision.remarks();
        var decided = transaction.execute(t -> {
            var change = store.lock(SettingChange.class, id);
            if (change == null) {
                throw IdentityErrors.settingChangeNotFound(id).toException();
            }
            if (approve) {
                if (change.getNewValue() != null) {
                    check(find(change.getKey()), change.getNewValue()); // weeks may have passed: the account may be closed by now
                }
                change.approve(CurrentUser.userName(), remarks);
            } else {
                change.reject(CurrentUser.userName(), remarks);
            }
            store.flush();
            return dto(change);
        });
        load();
        return decided;
    }

    /** Lays the approved settings over the settings file. */
    public void load() {
        var values = transaction.execute(t -> applied().values().stream().filter(c -> c.getNewValue() != null && definitions.containsKey(c.getKey().toLowerCase()))
            .collect(Collectors.toMap(SettingChange::getKey, SettingChange::getNewValue)));
        overrides.replace(values);
    }

    /** As {@link #load}; while the database cannot be read the last known settings stay. */
    public void tryLoad() {
        try {
            load();
        } catch (RuntimeException e) {
            LOG.error("The changed settings could not be read; those from before (at start: the settings file) apply. {}", e.getMessage());
        }
    }

    private SettingsDto read() {
        var applied = applied();
        var waiting = waiting();
        var settings = definitions.values().stream().map(d -> {
            var file = fileValue(d);
            var change = applied.get(d.key());
            var changed = change != null && change.getNewValue() != null;
            var pending = waiting.get(d.key());
            return new SettingDto(d.key(), moduleOf.get(d.key()), d.kind(), blank(changed ? change.getNewValue() : file), file, changed, d.min(), d.max(), d.choices(), d.required(),
                change == null ? null : change.getMaker(), change == null ? null : change.getVerifiedAt(), pending == null ? null : dto(pending));
        }).toList();
        return new SettingsDto(settings, approvals.isRequired(SettingChange.RECORD_TYPE) || CurrentUser.isSupervisedIn("core"), list(SettingKind.Account), list(SettingKind.Currency),
            list(SettingKind.Warehouse));
    }

    /** The last approved change of each key. */
    private Map<String, SettingChange> applied() {
        var last = new HashMap<String, SettingChange>();
        store.list(SettingChange.class, "select c from SettingChange c where c.status = ?1 order by c.verifiedAt", ApprovalStatus.Approved).forEach(c -> last.put(c.getKey(), c));
        return last;
    }

    private Map<String, SettingChange> waiting() {
        return store.list(SettingChange.class, "select c from SettingChange c where c.status = ?1", ApprovalStatus.Pending).stream().collect(Collectors.toMap(SettingChange::getKey, c -> c));
    }

    private SettingDefinition find(String key) {
        var found = key == null ? null : definitions.get(key.trim().toLowerCase());
        if (found == null) {
            throw IdentityErrors.settingUnknown(key).toException();
        }
        return found;
    }

    /** From the files and the environment, in the form {@link #check} gives; the standard when no file has it. */
    private String fileValue(SettingDefinition setting) {
        var keys = new ArrayList<>(List.of(setting.key()));
        keys.addAll(setting.fallbacks());
        var value = keys.stream().map(k -> blank(overrides.fileValue(k))).filter(v -> v != null).findFirst().orElse(setting.standard());
        return setting.kind() == SettingKind.Flag && value != null ? value.toLowerCase() : value;
    }

    private String check(SettingDefinition setting, String given) {
        var value = given.trim();
        if (value.isEmpty()) {
            if (setting.required()) {
                throw invalid(setting, "give a value.");
            }
            return value;
        }
        switch (setting.kind()) {
            case Flag -> {
                if (value.equalsIgnoreCase("true") || value.equalsIgnoreCase("false")) {
                    return value.toLowerCase();
                }
                throw invalid(setting, "give true or false.");
            }
            case Number -> {
                if (value.matches("[0-9]{1,9}") && Integer.parseInt(value) >= setting.min() && Integer.parseInt(value) <= setting.max()) {
                    return Integer.toString(Integer.parseInt(value));
                }
                throw invalid(setting, "give a whole number from " + setting.min() + " to " + setting.max() + ".");
            }
            case Text -> {
                if (value.length() <= setting.max() && value.chars().noneMatch(Character::isISOControl)) {
                    return value;
                }
                throw invalid(setting, "at most " + setting.max() + " characters on one line.");
            }
            case Choice -> {
                return setting.choices().stream().filter(value::equalsIgnoreCase).findFirst()
                    .orElseThrow(() -> invalid(setting, "give one of " + String.join(", ", setting.choices()) + "."));
            }
            default -> {
                var found = list(setting.kind()).stream().filter(c -> c.code().equalsIgnoreCase(value)).findFirst()
                    .orElseThrow(() -> invalid(setting, value + " was not found, or is not in use."));
                if (setting.kind() == SettingKind.Account && !setting.choices().contains(found.type())) {
                    throw invalid(setting, found.code() + " " + found.name() + " is of type " + found.type() + "; it must be " + String.join(" or ", setting.choices()) + ".");
                }
                return found.code();
            }
        }
    }

    private static RuntimeException invalid(SettingDefinition setting, String why) { return IdentityErrors.settingInvalid(setting.key(), why).toException(); }

    private List<Choice> list(SettingKind kind) { return choices.containsKey(kind) ? choices.get(kind).list() : List.of(); }

    private static String blank(String value) { return value == null || value.isBlank() ? null : value.trim(); }

    private static String orEmpty(String value) { return value == null ? "" : value; }

    private static SettingChangeDto dto(SettingChange c) {
        return new SettingChangeDto(c.getId(), c.getKey(), c.getOldValue(), c.getNewValue(), c.getStatus(), c.getMaker(),
            c.getStatus() == ApprovalStatus.Pending ? c.changedAt() : c.getCreatedAt(), c.getVerifiedBy(), c.getVerifiedAt(), c.getVerifierRemarks());
    }
}
