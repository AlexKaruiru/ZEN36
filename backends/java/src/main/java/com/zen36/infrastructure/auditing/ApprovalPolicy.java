package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingOverrides;
import org.springframework.core.env.Environment;
import com.zen36.infrastructure.security.CurrentUser;
import java.util.Map;
import org.springframework.stereotype.Component;

/**
 * Does this kind of record ("fin.tax_code") need a second person? Settings zen36.approvals.required-by-default,
 * zen36.approvals.modules.fin.required and zen36.approvals.modules.fin.records.tax_code, the same lookup as "Approvals" in
 * .NET. A user "supervised:fin" always needs a checker in that module.
 */
@Component
public class ApprovalPolicy {

    public static final String SUPERVISION_PREFIX = "supervised:";
    public static final String NOT_REQUIRED_REASON = "Auto-approved: approval not required by configuration.";

    public record Options(Boolean requiredByDefault, Map<String, ModuleOptions> modules) {
        public Options {
            requiredByDefault = requiredByDefault == null || requiredByDefault;
            modules = modules == null ? Map.of() : modules;
        }
    }

    public record ModuleOptions(Boolean required, Map<String, Boolean> records) { }

    private final Live<Options> live;

    public ApprovalPolicy(Environment environment, SettingOverrides overrides) {
        live = new Live<>(Options.class, "zen36.approvals", environment, overrides);
    }

    public boolean isRequired(String recordType) {
        var options = live.get();
        var dot = recordType.indexOf('.');
        var module = find(options.modules(), dot > 0 ? recordType.substring(0, dot) : recordType);
        if (module == null) {
            return options.requiredByDefault();
        }
        var record = module.records() == null || dot <= 0 ? null : find(module.records(), recordType.substring(dot + 1));
        return record != null ? record : module.required() != null ? module.required() : options.requiredByDefault();
    }

    /** Call after creating or editing: approved at once by its maker when no approval is needed, else it stays Pending. */
    public void apply(ApprovableEntity record, String recordType) {
        var dot = recordType.indexOf('.');
        var module = dot > 0 ? recordType.substring(0, dot) : recordType;
        if (record.getStatus() == ApprovalStatus.Pending && !isRequired(recordType) && !CurrentUser.isSupervisedIn(module)) {
            record.autoApprove(CurrentUser.userName(), NOT_REQUIRED_REASON);
        }
    }

    /** Spring drops "_" from map keys while binding, so compare letters and digits only. */
    private static <T> T find(Map<String, T> map, String key) {
        return map.entrySet().stream().filter(e -> plain(e.getKey()).equals(plain(key))).map(Map.Entry::getValue).findFirst().orElse(null);
    }

    private static String plain(String key) {
        return key.replaceAll("[^A-Za-z0-9]", "").toLowerCase();
    }
}
