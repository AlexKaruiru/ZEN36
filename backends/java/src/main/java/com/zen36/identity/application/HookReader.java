package com.zen36.identity.application;

import com.zen36.identity.domain.ImportHook;
import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeParseException;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.regex.Pattern;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ArrayNode;
import tools.jackson.databind.node.ObjectNode;

/** Finds our fields in what another system sent. The same rules as HookReader in .NET. */
final class HookReader {

    record Found(ArrayNode rows, List<RowImport.Problem> problems) { }

    private static final class NotReadable extends RuntimeException {
        NotReadable(String kind) { super(kind, null, false, false); }
    }

    /** 1200.5 or 1,200.50; never 1,5, which means something else elsewhere. */
    private static final Pattern NUMBER = Pattern.compile("-?([0-9]+|[0-9]{1,3}(,[0-9]{3})+)(\\.[0-9]+)?([eE][+-]?[0-9]{1,2})?");

    private HookReader() { }

    static Found read(JsonNode body, String rowsAt, List<ImportHook.Field> fields, ImportTarget.Info target) {
        var rows = JsonMapper.shared().createArrayNode();
        var problems = new ArrayList<RowImport.Problem>();
        var found = rowsAt == null ? body : at(body, rowsAt);
        List<JsonNode> records = found == null ? List.of() : found.isArray() ? found.valueStream().toList() : found.isObject() ? List.of(found) : List.of();
        if (records.isEmpty() || records.size() > RowImport.MAX_ROWS) {
            problems.add(new RowImport.Problem(1, "hook.rows",
                "1 to " + RowImport.MAX_ROWS + " records are needed" + (rowsAt == null ? "" : " at " + rowsAt) + ", not " + records.size() + "."));
            return new Found(rows, problems);
        }
        for (var i = 0; i < records.size(); i++) {
            var row = rows.addObject();
            for (var field : target.fields()) {
                var from = fields.stream().filter(f -> f.field().equals(field.name())).findFirst().orElse(null);
                var place = from == null ? null : from.from();
                String text = null;
                try {
                    text = place == null ? null : text(at(records.get(i), place));
                    if (text == null && from != null) {
                        text = from.value();
                    }
                    if (text != null) {
                        put(row, field, text);
                    } else if (field.required()) {
                        problems.add(new RowImport.Problem(i + 1, "hook.missing", field.name() + ": nothing found" + (place == null ? "" : " at " + place) + "."));
                    }
                } catch (NotReadable e) {
                    var shown = text == null ? place : text.substring(0, Math.min(text.length(), 50));
                    problems.add(new RowImport.Problem(i + 1, "hook.value", field.name() + ": " + shown + " is not " + e.getMessage() + "."));
                }
            }
        }
        return new Found(rows, problems);
    }

    /** customer.name, lines.0.sku. Null when there is nothing. */
    private static JsonNode at(JsonNode from, String path) {
        var at = from;
        for (var step : path.split("\\.")) {
            at = at.isObject() ? at.get(step) : at.isArray() && step.matches("[0-9]{1,9}") ? at.get(Integer.parseInt(step)) : null;
            if (at == null) {
                return null;
            }
        }
        return at;
    }

    private static String text(JsonNode value) {
        if (value == null || value.isNull()) {
            return null;
        }
        if (value.isContainer()) {
            throw new NotReadable("one value");
        }
        var text = value.isNumber() ? value.decimalValue().toString() : value.asString().trim();
        return text.isEmpty() ? null : text;
    }

    private static void put(ObjectNode row, ImportTarget.Field field, String text) {
        switch (field.type()) {
            case "number" -> row.put(field.name(), number(text, "a number"));
            case "whole" -> {
                try {
                    row.put(field.name(), number(text, "a whole number").intValueExact());
                } catch (ArithmeticException e) {
                    throw new NotReadable("a whole number");
                }
            }
            case "day" -> row.put(field.name(), day(text));
            case "choice" -> row.put(field.name(), field.choices().stream().filter(c -> c.equalsIgnoreCase(text)).findFirst()
                .orElseThrow(() -> new NotReadable("one of " + String.join(", ", field.choices()))));
            case "yesNo" -> row.put(field.name(), switch (text.toLowerCase(Locale.ROOT)) {
                case "true", "yes", "y", "1" -> true;
                case "false", "no", "n", "0" -> false;
                default -> throw new NotReadable("yes or no");
            });
            default -> {
                if (text.indexOf('\0') >= 0) {
                    throw new NotReadable("text");
                }
                row.put(field.name(), text);
            }
        }
    }

    private static BigDecimal number(String text, String kind) {
        if (!NUMBER.matcher(text).matches() || text.length() > 40) {
            throw new NotReadable(kind);
        }
        return new BigDecimal(text.replace(",", ""));
    }

    private static String day(String text) {
        try {
            if (text.length() >= 10 && (text.length() == 10 || text.charAt(10) == 'T' || text.charAt(10) == ' ')) {
                return LocalDate.parse(text.substring(0, 10)).toString();
            }
        } catch (DateTimeParseException e) {
            // said below
        }
        throw new NotReadable("a day such as 2027-01-31");
    }
}
