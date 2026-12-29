package com.zen36.infrastructure.modularity;

import java.io.IOException;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import java.util.TreeSet;
import org.springframework.boot.context.properties.bind.Bindable;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.core.env.Environment;
import org.springframework.core.io.support.PathMatchingResourcePatternResolver;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/** The switched-on modules from modules/*.json (always-on ones plus zen36.licensing.enabled-modules), like ModuleRegistry in .NET. */
@Component
public class ModuleRegistry {

    public record Module(String code, String name, String dbSchema, boolean alwaysOn, List<String> permissions) { }

    private final List<Module> enabled = new ArrayList<>();
    private final Set<String> permissions = new TreeSet<>();
    private final Set<String> known = new TreeSet<>();

    public ModuleRegistry(Environment environment) throws IOException {
        var wanted = Binder.get(environment).bind("zen36.licensing.enabled-modules", Bindable.listOf(String.class)).orElse(List.of());
        var needs = new java.util.HashMap<String, List<String>>();
        for (var resource : new PathMatchingResourcePatternResolver().getResources("classpath*:modules/*.json")) {
            try (var in = resource.getInputStream()) {
                var node = JsonMapper.shared().readTree(in);
                var perms = new ArrayList<String>();
                node.path("permissions").forEach(p -> perms.add(p.asString()));
                var module = new Module(node.path("code").asString(), node.path("name").asString(), node.path("dbSchema").asString(),
                    node.path("alwaysOn").asBoolean(false), List.copyOf(perms));
                known.add(module.code());
                node.path("dependsOn").forEach(d -> needs.computeIfAbsent(module.code(), c -> new ArrayList<>()).add(d.asString()));
                if (module.alwaysOn() || wanted.contains(module.code())) {
                    enabled.add(module);
                    permissions.addAll(perms);
                }
            }
        }
        for (var module : enabled) {
            for (var needed : needs.getOrDefault(module.code(), List.of())) {
                if (!isEnabled(needed)) {
                    throw new IllegalStateException("Module '" + module.code() + "' needs '" + needed + "': add it to zen36.licensing.enabled-modules.");
                }
            }
        }
        enabled.sort((a, b) -> a.alwaysOn() == b.alwaysOn() ? a.code().compareTo(b.code()) : a.alwaysOn() ? -1 : 1);
    }

    public List<Module> enabled() { return List.copyOf(enabled); }

    /** Every permission of the switched-on modules. */
    public Set<String> permissions() { return Set.copyOf(permissions); }

    /** Every module code of the product, switched on or not. */
    public Set<String> known() { return Set.copyOf(known); }

    public boolean isEnabled(String code) { return enabled.stream().anyMatch(m -> m.code().equals(code)); }
}
