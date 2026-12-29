package com.zen36;

import com.zen36.infrastructure.modularity.SwitchedOffFilter;
import java.util.Arrays;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.SpringBootConfiguration;
import org.springframework.boot.WebApplicationType;
import org.springframework.boot.autoconfigure.AutoConfigurationExcludeFilter;
import org.springframework.boot.autoconfigure.EnableAutoConfiguration;
import org.springframework.boot.context.TypeExcludeFilter;
import org.springframework.context.annotation.ComponentScan.Filter;
import org.springframework.context.annotation.ComponentScan;
import org.springframework.context.annotation.FilterType;
import org.springframework.modulith.Modulithic;

/** Java counterpart of Zen36.Host. Each sub-package (ledger, hr, ...) is one Spring Modulith module; those a client does not have are not loaded. */
@Modulithic
@SpringBootConfiguration
@EnableAutoConfiguration
@ComponentScan(excludeFilters = {@Filter(type = FilterType.CUSTOM, classes = TypeExcludeFilter.class), @Filter(type = FilterType.CUSTOM, classes = AutoConfigurationExcludeFilter.class),
    @Filter(type = FilterType.CUSTOM, classes = SwitchedOffFilter.class)})
public class Zen36Application {

    public static void main(String[] args) {
        // Commands that exit when done. `migrate`: only the pending SQL migrations of the switched-on modules (same as
        // `Zen36.Host migrate`). `seed-demo`: development only, also the demo roles and users (identity's SeedDemoCommand);
        // the demo business data comes from `Zen36.Host seed-demo` in .NET, which has every module.
        if (Arrays.asList(args).contains("migrate") || Arrays.asList(args).contains("seed-demo")) {
            var app = new SpringApplication(Zen36Application.class);
            app.setWebApplicationType(WebApplicationType.NONE);
            app.setDefaultProperties(java.util.Map.of("zen36.database.migrate-on-startup", "true", "zen36.workers.enabled", "false"));
            System.exit(SpringApplication.exit(app.run(args)));
        }
        SpringApplication.run(Zen36Application.class, args);
    }
}
