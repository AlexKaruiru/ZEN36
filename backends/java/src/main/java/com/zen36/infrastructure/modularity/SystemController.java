package com.zen36.infrastructure.modularity;

import java.util.List;
import java.util.Map;
import java.util.TreeSet;
import org.springframework.boot.context.properties.bind.Bindable;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.core.env.Environment;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * The licensed modules in this client's menu order (ClientMenu in .NET). zen36.menu.order: these first, the rest after them, core last unless
 * listed. zen36.menu.screens.fin: the only menu entries shown, by address. It only shapes the menu; licence and permissions decide.
 */
@RestController
@RequestMapping("/api/v1/system")
public class SystemController {

    /** screens: null = all. */
    public record ModuleEntitlementDto(String code, String name, List<String> screens) { }

    private final List<ModuleEntitlementDto> modules;

    public SystemController(ModuleRegistry registry, Environment environment) {
        var binder = Binder.get(environment);
        var order = binder.bind("zen36.menu.order", Bindable.listOf(String.class)).orElse(List.of());
        var screens = binder.bind("zen36.menu.screens", Bindable.mapOf(String.class, String[].class)).orElse(Map.of());
        check(order, registry, "zen36.menu.order");
        check(screens.keySet(), registry, "zen36.menu.screens");
        modules = registry.enabled().stream().sorted(java.util.Comparator.comparingInt(m -> {
            var i = order.indexOf(m.code());
            return i >= 0 ? i : m.alwaysOn() ? Integer.MAX_VALUE : order.size();
        })).map(m -> new ModuleEntitlementDto(m.code(), m.name(), screens.containsKey(m.code()) ? List.of(screens.get(m.code())) : null)).toList();
    }

    /** A wrong code is a typing mistake and stops the start. */
    private static void check(Iterable<String> codes, ModuleRegistry registry, String setting) {
        for (var code : codes) {
            if (!registry.known().contains(code)) {
                throw new IllegalStateException(setting + ": unknown module " + code + ". Known: " + String.join(", ", new TreeSet<>(registry.known())) + ".");
            }
        }
    }

    @GetMapping("/modules")
    public List<ModuleEntitlementDto> modules() { return modules; }
}
