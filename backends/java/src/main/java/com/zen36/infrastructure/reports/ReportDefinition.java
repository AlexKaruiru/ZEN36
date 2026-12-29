package com.zen36.infrastructure.reports;

import java.util.List;

/**
 * A report a module declares. Data only: how it looks and in which file is for Reporting.
 *
 * @param code module.name, such as fin.trial_balance
 * @param permission one of the module's own
 */
public record ReportDefinition(String code, String name, String module, String permission, String description, List<ReportParameter> parameters, List<ReportColumn> columns) {

    public enum ParameterType { Date, Text, Number, Boolean }

    public enum ColumnType { Text, Number, Money, Date }

    public record ReportParameter(String name, String label, ParameterType type, boolean required) {

        public static ReportParameter of(String name, String label, ParameterType type) { return new ReportParameter(name, label, type, false); }

        public static ReportParameter needed(String name, String label, ParameterType type) { return new ReportParameter(name, label, type, true); }
    }

    public record ReportColumn(String key, String label, ColumnType type) {

        public static ReportColumn text(String key, String label) { return new ReportColumn(key, label, ColumnType.Text); }

        public static ReportColumn number(String key, String label) { return new ReportColumn(key, label, ColumnType.Number); }

        public static ReportColumn money(String key, String label) { return new ReportColumn(key, label, ColumnType.Money); }

        public static ReportColumn date(String key, String label) { return new ReportColumn(key, label, ColumnType.Date); }
    }
}
