package com.zen36.infrastructure.settings;

import java.util.Arrays;
import java.util.List;

/**
 * One setting that a client may change on the settings screen, SettingDefinition in .NET. What is not declared stays in the settings file.
 * key: the name both backends share ("Iam:MaxFailedLogins"; here it is zen36.iam.max-failed-logins). standard: what applies when no file sets it.
 * fallbacks: keys that give the value when the key itself is not set, nearest first.
 */
public record SettingDefinition(String key, SettingKind kind, String standard, Integer min, Integer max, List<String> choices, boolean required, List<String> fallbacks) {

    public static SettingDefinition flag(String key, boolean standard) {
        return new SettingDefinition(key, SettingKind.Flag, Boolean.toString(standard), null, null, List.of(), true, List.of());
    }

    public static SettingDefinition number(String key, int standard, int min, int max) {
        return new SettingDefinition(key, SettingKind.Number, Integer.toString(standard), min, max, List.of(), true, List.of());
    }

    /** May be left empty. max: most characters. */
    public static SettingDefinition text(String key, String standard, int max) {
        return new SettingDefinition(key, SettingKind.Text, standard, null, max, List.of(), false, List.of());
    }

    /** The code of a currency in the ledger. */
    public static SettingDefinition currency(String key, String standard) { return new SettingDefinition(key, SettingKind.Currency, standard, null, null, List.of(), true, List.of()); }

    /** types: Asset, Liability, Equity, Income, Expense. */
    public static SettingDefinition account(String key, String... types) {
        return new SettingDefinition(key, SettingKind.Account, null, null, null, List.of(types), true, List.of());
    }

    /** One of the values of an enum. */
    public static SettingDefinition choice(String key, Enum<?> standard) {
        var names = Arrays.stream(standard.getDeclaringClass().getEnumConstants()).map(Enum::name).toList();
        return new SettingDefinition(key, SettingKind.Choice, standard.name(), null, null, names, true, List.of());
    }

    public static SettingDefinition oneOf(String key, String standard, List<String> values) {
        return new SettingDefinition(key, SettingKind.Choice, standard, null, null, values, true, List.of());
    }

    /** The code of a warehouse in Inventory. */
    public static SettingDefinition warehouse(String key) { return new SettingDefinition(key, SettingKind.Warehouse, null, null, null, List.of(), true, List.of()); }

    /** Does this record (e.g. "fin.ar_invoice") need a second person? Read by the approval policy. */
    public static SettingDefinition approval(String recordType) {
        var dot = recordType.indexOf('.');
        var module = "Approvals:Modules:" + recordType.substring(0, dot);
        return new SettingDefinition(module + ":Records:" + recordType.substring(dot + 1), SettingKind.Flag, "true", null, null, List.of(), true,
            List.of(module + ":Required", "Approvals:RequiredByDefault"));
    }
}
