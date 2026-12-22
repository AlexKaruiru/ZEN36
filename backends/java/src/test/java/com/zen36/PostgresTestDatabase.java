package com.zen36;

import java.io.FileInputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.sql.DriverManager;
import java.util.Map;
import java.util.UUID;
import org.yaml.snakeyaml.Yaml;

/**
 * A throw-away PostgreSQL database per test class, like LocalTestDatabase in .NET: server and login from the git-ignored
 * application-local.yml (spring.datasource) or ZEN36_TEST_PG_URL / _USER / _PASSWORD; the login needs CREATEDB.
 */
public final class PostgresTestDatabase {

    public final String url;
    public final String user;
    public final String password;
    private final String server;
    private final String name;

    private PostgresTestDatabase(String server, String user, String password) throws Exception {
        this.server = server;
        this.user = user;
        this.password = password;
        this.name = "zen36_test_java_" + UUID.randomUUID().toString().replace("-", "");
        try (var c = DriverManager.getConnection(server + "postgres", user, password); var s = c.createStatement()) {
            s.execute("CREATE DATABASE " + name);
        }
        this.url = server + name;
    }

    /** Null when no server is configured (the test is then skipped). */
    @SuppressWarnings("unchecked")
    public static PostgresTestDatabase createOrNull() throws Exception {
        var env = System.getenv("ZEN36_TEST_PG_URL");
        if (env != null) {
            return new PostgresTestDatabase(env.endsWith("/") ? env : env + "/", System.getenv("ZEN36_TEST_PG_USER"), System.getenv("ZEN36_TEST_PG_PASSWORD"));
        }
        var file = Path.of("application-local.yml");
        if (!Files.exists(file)) {
            return null;
        }
        try (var in = new FileInputStream(file.toFile())) {
            Map<String, Object> root = new Yaml().load(in);
            var ds = (Map<String, Object>) ((Map<String, Object>) root.get("spring")).get("datasource");
            var full = (String) ds.get("url");
            return new PostgresTestDatabase(full.substring(0, full.lastIndexOf('/') + 1), (String) ds.get("username"), String.valueOf(ds.get("password")));
        }
    }

    public void drop() throws Exception {
        try (var c = DriverManager.getConnection(server + "postgres", user, password); var s = c.createStatement()) {
            s.execute("DROP DATABASE IF EXISTS " + name + " WITH (FORCE)");
        }
    }
}
