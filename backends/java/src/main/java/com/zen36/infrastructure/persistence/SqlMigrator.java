package com.zen36.infrastructure.persistence;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.sql.Connection;
import java.sql.SQLException;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.regex.Pattern;
import javax.sql.DataSource;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.core.io.support.PathMatchingResourcePatternResolver;

/**
 * Runs db/postgres/migrations exactly as the .NET SqlMigrator does (contract in db/postgres/migrations/README.md): advisory
 * lock, schema and history table, refuse a changed or missing applied file, then each pending file in its own transaction.
 */
public final class SqlMigrator {

    private static final Logger LOG = LoggerFactory.getLogger(SqlMigrator.class);
    private static final Pattern FILE = Pattern.compile("^([0-9]{3})_[a-z0-9_]+$");
    private static final Pattern SCHEMA = Pattern.compile("^[a-z][a-z0-9_]{0,30}$");
    private static final String RUNNER = "zen36-java";

    private final DataSource dataSource;

    public SqlMigrator(DataSource dataSource) {
        this.dataSource = dataSource;
    }

    /** The files of one schema from the classpath (migrations/&lt;schema&gt;/*.sql), numbered 001, 002, ... without gaps. */
    public static List<SqlMigration> fromClasspath(String schema) {
        try {
            var migrations = new ArrayList<SqlMigration>();
            for (var resource : new PathMatchingResourcePatternResolver().getResources("classpath*:migrations/" + schema + "/*.sql")) {
                var name = resource.getFilename().substring(0, resource.getFilename().length() - 4);
                var match = FILE.matcher(name);
                if (!match.matches()) {
                    throw new IllegalStateException("Migration file '" + name + ".sql' must be named NNN_lower_case_words.sql.");
                }
                try (var in = resource.getInputStream()) {
                    migrations.add(new SqlMigration(Integer.parseInt(match.group(1)), name, new String(in.readAllBytes(), StandardCharsets.UTF_8)));
                }
            }
            migrations.sort(Comparator.comparingInt(SqlMigration::version));
            for (var i = 0; i < migrations.size(); i++) {
                if (migrations.get(i).version() != i + 1) {
                    throw new IllegalStateException("Migrations for schema '" + schema + "' must be numbered 001, 002, ... without gaps; found "
                        + migrations.get(i).name() + ".");
                }
            }
            return migrations;
        } catch (IOException e) {
            throw new IllegalStateException("Cannot read migrations for " + schema, e);
        }
    }

    /** Applies what is pending; returns how many files ran. */
    public int migrate(String schema, List<SqlMigration> migrations) throws SQLException {
        if (!SCHEMA.matcher(schema).matches()) {
            throw new IllegalArgumentException("Invalid schema name '" + schema + "'.");
        }

        try (var connection = dataSource.getConnection()) {
            connection.setAutoCommit(true);
            execute(connection, "SELECT pg_advisory_lock(hashtext('zen36.migrations'))");
            try {
                execute(connection, """
                    CREATE SCHEMA IF NOT EXISTS %1$s;
                    CREATE TABLE IF NOT EXISTS %1$s.schema_migrations (
                        version     integer      PRIMARY KEY,
                        name        text         NOT NULL,
                        checksum    char(64)     NOT NULL,
                        applied_by  text         NOT NULL,
                        applied_at  timestamptz  NOT NULL DEFAULT now(),
                        runner      text         NOT NULL
                    );
                    """.formatted(schema));
                var applied = applied(connection, schema);
                var byVersion = new HashMap<Integer, SqlMigration>();
                migrations.forEach(m -> byVersion.put(m.version(), m));
                for (var entry : applied.entrySet()) {
                    var file = byVersion.get(entry.getKey());
                    if (file == null) {
                        throw new IllegalStateException(schema + ": migration " + entry.getValue()[0] + " is applied in the database but its file is missing.");
                    }
                    if (!file.checksum().equals(entry.getValue()[1].trim())) {
                        throw new IllegalStateException(schema + ": migration " + entry.getValue()[0]
                            + " was changed after it was applied. Never edit an applied migration; add a new file.");
                    }
                }

                var ran = 0;
                for (var migration : migrations) {
                    if (applied.containsKey(migration.version())) {
                        continue;
                    }

                    LOG.info("Applying migration {}/{}", schema, migration.name());
                    connection.setAutoCommit(false);
                    try {
                        execute(connection, migration.sql());
                        try (var record = connection.prepareStatement(
                            "INSERT INTO " + schema + ".schema_migrations (version, name, checksum, applied_by, runner) VALUES (?, ?, ?, current_user, ?)")) {
                            record.setInt(1, migration.version());
                            record.setString(2, migration.name());
                            record.setString(3, migration.checksum());
                            record.setString(4, RUNNER);
                            record.executeUpdate();
                        }
                        connection.commit();
                        ran++;
                    } catch (SQLException | RuntimeException e) {
                        connection.rollback();
                        throw e;
                    } finally {
                        connection.setAutoCommit(true);
                    }
                }

                return ran;
            } finally {
                execute(connection, "SELECT pg_advisory_unlock(hashtext('zen36.migrations'))");
            }
        }
    }

    private static void execute(Connection connection, String sql) throws SQLException {
        try (var statement = connection.createStatement()) {
            statement.execute(sql);
        }
    }

    private static Map<Integer, String[]> applied(Connection connection, String schema) throws SQLException {
        var applied = new HashMap<Integer, String[]>();
        try (var statement = connection.createStatement();
             var rows = statement.executeQuery("SELECT version, name, checksum FROM " + schema + ".schema_migrations")) {
            while (rows.next()) {
                applied.put(rows.getInt(1), new String[] {rows.getString(2), rows.getString(3)});
            }
        }
        return applied;
    }
}
