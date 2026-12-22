package com.zen36.infrastructure.persistence;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.sql.SQLException;
import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.regex.Pattern;
import javax.sql.DataSource;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.config.BeanPostProcessor;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;
import org.springframework.boot.context.properties.bind.Bindable;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.core.io.support.PathMatchingResourcePatternResolver;

/**
 * Migrates the schemas of the switched-on modules (modules/*.json: always-on ones first, then zen36.licensing.enabled-modules)
 * when zen36.database.migrate-on-startup is true, before JPA starts (so ddl-auto=validate checks the migrated tables).
 */
@Configuration(proxyBeanMethods = false)
public class Migrations {

    private static final Logger LOG = LoggerFactory.getLogger(Migrations.class);
    private static final Pattern FIELD = Pattern.compile("\"(code|dbSchema|alwaysOn)\"\\s*:\\s*(\"([^\"]*)\"|true|false)");

    /**
     * Runs as soon as the DataSource exists, so it always comes before JPA (which needs the DataSource) and its validation.
     */
    @Bean
    static BeanPostProcessor zen36Migrations(Environment environment) {
        return new BeanPostProcessor() {
            private boolean done;

            @Override
            public Object postProcessAfterInitialization(Object bean, String beanName) {
                if (bean instanceof DataSource dataSource && !done && environment.getProperty("zen36.database.migrate-on-startup", Boolean.class, false)) {
                    done = true;
                    try {
                        var total = migrateAll(dataSource, Binder.get(environment).bind("zen36.licensing.enabled-modules", Bindable.listOf(String.class)).orElse(List.of()));
                        LOG.info("Migrations done: {} file(s) applied", total);
                    } catch (IOException | SQLException e) {
                        throw new IllegalStateException("Migrations failed: " + e.getMessage(), e);
                    }
                }
                return bean;
            }
        };
    }

    /** The database schemas to migrate, in order: always-on modules, then the enabled ones as listed. */
    public static List<String> schemas(List<String> enabled) throws IOException {
        record Manifest(String code, String schema, boolean alwaysOn) { }
        var manifests = new ArrayList<Manifest>();
        for (var resource : new PathMatchingResourcePatternResolver().getResources("classpath*:modules/*.json")) {
            try (var in = resource.getInputStream()) {
                String code = null, schema = null;
                var alwaysOn = false;
                var m = FIELD.matcher(new String(in.readAllBytes(), StandardCharsets.UTF_8));
                while (m.find()) {
                    switch (m.group(1)) {
                        case "code" -> code = code == null ? m.group(3) : code;
                        case "dbSchema" -> schema = schema == null ? m.group(3) : schema;
                        default -> alwaysOn = "true".equals(m.group(2));
                    }
                }
                if (code != null && schema != null) {
                    manifests.add(new Manifest(code, schema, alwaysOn));
                }
            }
        }

        var schemas = new LinkedHashSet<String>();
        manifests.stream().filter(Manifest::alwaysOn).forEach(x -> schemas.add(x.schema()));
        for (var code : enabled) {
            var found = manifests.stream().filter(x -> x.code().equals(code.trim())).findFirst()
                .orElseThrow(() -> new IllegalStateException("Unknown module '" + code + "' in zen36.licensing.enabled-modules."));
            schemas.add(found.schema());
        }

        return List.copyOf(schemas);
    }

    /** For the `migrate` command: migrate and report, without a web server. */
    public static int migrateAll(DataSource dataSource, List<String> enabled) throws IOException, SQLException {
        var migrator = new SqlMigrator(dataSource);
        var total = 0;
        for (var schema : schemas(enabled)) {
            total += migrator.migrate(schema, SqlMigrator.fromClasspath(schema));
        }
        return total;
    }
}
