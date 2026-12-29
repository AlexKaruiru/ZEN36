package com.zen36.infrastructure.modularity;

import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import org.springframework.boot.context.properties.bind.Bindable;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.core.env.Environment;

/**
 * Which classes belong to a module the client has (zen36.licensing.enabled-modules). The classes of the others are never loaded: no routes,
 * no tables expected in the database, as in .NET where a module that is off is not registered.
 */
public final class SwitchedOn {

    private static final String ROOT = "com.zen36.";

    /** Package to licence code. A module without a line here stops the start. */
    private static final Map<String, String> CODES = Map.ofEntries(
        Map.entry("identity", "core"), Map.entry("ledger", "fin"), Map.entry("fixedassets", "fa"), Map.entry("tax", "tax"),
        Map.entry("inventory", "inv"), Map.entry("procurement", "proc"), Map.entry("sales", "sales"), Map.entry("pos", "pos"),
        Map.entry("hr", "hr"), Map.entry("crm", "crm"), Map.entry("projects", "prj"), Map.entry("banking", "bnk"), Map.entry("legal", "legal"),
        Map.entry("desk", "desk"), Map.entry("edms", "edms"), Map.entry("reporting", "rpt"), Map.entry("healthcare", "hms"), Map.entry("education", "edu"));

    /** Always on, or no module at all. */
    private static final Set<String> ALWAYS = Set.of("core", "fin");
    private static final Set<String> SHARED = Set.of("infrastructure", "sharedkernel");

    private final Set<String> enabled;

    public SwitchedOn(Environment environment) {
        enabled = new HashSet<>(Binder.get(environment).bind("zen36.licensing.enabled-modules", Bindable.listOf(String.class)).orElse(List.of()));
        enabled.addAll(ALWAYS);
    }

    public boolean includes(String className) {
        if (!className.startsWith(ROOT) || className.indexOf('.', ROOT.length()) < 0) {
            return true;
        }
        var part = className.substring(ROOT.length(), className.indexOf('.', ROOT.length()));
        if (SHARED.contains(part)) {
            return true;
        }
        var code = CODES.get(part);
        if (code == null) {
            throw new IllegalStateException("Package " + ROOT + part + " has no licence code: add it to SwitchedOn.");
        }
        return enabled.contains(code);
    }
}
