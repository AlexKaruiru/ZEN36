package com.zen36;

import java.util.Arrays;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.WebApplicationType;
import org.springframework.boot.autoconfigure.SpringBootApplication;

/** Java counterpart of Zen36.Host. Each sub-package (ledger, hr, ...) is one Spring Modulith module. */
@SpringBootApplication
public class Zen36Application {

    public static void main(String[] args) {
        // `migrate`: apply pending SQL migrations for the switched-on modules, then exit (same as `Zen36.Host migrate`).
        if (Arrays.asList(args).contains("migrate")) {
            var app = new SpringApplication(Zen36Application.class);
            app.setWebApplicationType(WebApplicationType.NONE);
            app.setDefaultProperties(java.util.Map.of("zen36.database.migrate-on-startup", "true"));
            System.exit(SpringApplication.exit(app.run(args)));
        }

        SpringApplication.run(Zen36Application.class, args);
    }
}
