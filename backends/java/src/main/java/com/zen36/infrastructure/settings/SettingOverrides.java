package com.zen36.infrastructure.settings;

import com.zen36.sharedkernel.BusinessTime;
import java.util.HashMap;
import java.util.Map;
import java.util.TreeMap;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.boot.context.properties.source.ConfigurationPropertyName;
import org.springframework.boot.context.properties.source.ConfigurationPropertySources;
import org.springframework.core.env.ConfigurableEnvironment;
import org.springframework.core.env.MapPropertySource;
import org.springframework.stereotype.Component;

/**
 * Settings changed on the settings screen, laid over the files and the environment, like SettingOverrides in .NET. {@link Live} options are
 * read again after a change, so it applies without a restart.
 */
@Component
public class SettingOverrides {

    private static final String SOURCE = "zen36Settings";

    private final ConfigurableEnvironment environment;
    private Map<String, String> current = Map.of();
    private volatile int version;

    public SettingOverrides(ConfigurableEnvironment environment) { this.environment = environment; }

    /** All of them at once, by shared key; a key that is no longer there goes back to the file's value. */
    public synchronized void replace(Map<String, String> values) {
        var wanted = new TreeMap<String, String>();
        values.forEach((key, value) -> wanted.put(property(key), value));
        if (wanted.equals(current)) {
            return;
        }
        current = wanted;
        var sources = environment.getPropertySources();
        sources.remove(SOURCE);
        sources.addFirst(new MapPropertySource(SOURCE, new HashMap<>(wanted)));
        version++;
        BusinessTime.use(environment.getProperty("zen36.company.time-zone"));
    }

    /** What the files and the environment say, without the overrides; null when nothing does. */
    public String fileValue(String key) {
        var files = environment.getPropertySources().stream().filter(s -> !s.getName().equals(SOURCE) && !ConfigurationPropertySources.isAttachedConfigurationPropertySource(s)).toList();
        return new Binder(ConfigurationPropertySources.from(files)).bind(ConfigurationPropertyName.adapt(property(key), '.'), org.springframework.boot.context.properties.bind.Bindable.of(String.class))
            .orElse(null);
    }

    int version() { return version; }

    /** "Iam:MaxFailedLogins" is zen36.iam.max-failed-logins. */
    static String property(String key) {
        var parts = key.split(":");
        for (var i = 0; i < parts.length; i++) {
            parts[i] = parts[i].replaceAll("([a-z0-9])([A-Z])", "$1-$2").toLowerCase();
        }
        return "zen36." + String.join(".", parts);
    }
}
