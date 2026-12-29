package com.zen36.infrastructure.settings;

import org.springframework.boot.context.properties.bind.Bindable;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.core.env.Environment;

/** Options as they are now: read again after a change on the settings screen (IOptionsMonitor in .NET). */
public final class Live<T> {

    private record Read<T>(int version, T value) { }

    private final Class<T> type;
    private final String prefix;
    private final Environment environment;
    private final SettingOverrides overrides;
    private volatile Read<T> read;

    public Live(Class<T> type, String prefix, Environment environment, SettingOverrides overrides) {
        this.type = type;
        this.prefix = prefix;
        this.environment = environment;
        this.overrides = overrides;
        get(); // a wrong value in the settings file stops the start
    }

    public T get() {
        var now = overrides.version();
        var known = read;
        if (known == null || known.version() != now) {
            known = new Read<>(now, Binder.get(environment).bindOrCreate(prefix, Bindable.of(type)));
            read = known;
        }
        return known.value();
    }
}
