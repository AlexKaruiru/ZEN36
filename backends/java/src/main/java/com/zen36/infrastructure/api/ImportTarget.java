package com.zen36.infrastructure.api;

import java.util.List;
import java.util.function.Consumer;
import org.springframework.core.io.ClassPathResource;
import tools.jackson.core.type.TypeReference;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.node.ArrayNode;

/** Takes records for one list, whatever module it is in. A module has a bean for each code of its own in contracts/imports.json, the same file as for .NET. */
public interface ImportTarget {

    /** @param type text, number, whole, day or choice */
    record Field(String name, String type, boolean required, List<String> choices) { }

    record Info(String code, String module, String permission, List<Field> fields) { }

    List<Info> ALL = read();

    String code();

    /** @param rows objects with the fields of the list, already of the right type */
    RowImport.Result run(boolean checkOnly, ArrayNode rows);

    /** @param create the step for one record, the same as behind the list's own address */
    static <T> ImportTarget of(String code, Class<T> type, RowImport rowImport, Consumer<T> create) {
        return new ImportTarget() {
            @Override
            public String code() { return code; }

            @Override
            public RowImport.Result run(boolean checkOnly, ArrayNode rows) {
                return rowImport.run(new RowImport.Request<>(checkOnly, rows.valueStream().map(r -> JsonMapper.shared().treeToValue(r, type)).toList()), create);
            }
        };
    }

    private static List<Info> read() {
        try (var in = new ClassPathResource("contracts/imports.json").getInputStream()) {
            return JsonMapper.shared().readValue(in, new TypeReference<List<Info>>() { });
        } catch (java.io.IOException e) {
            throw new java.io.UncheckedIOException(e);
        }
    }
}
