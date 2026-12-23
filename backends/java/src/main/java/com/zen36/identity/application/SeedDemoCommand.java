package com.zen36.identity.application;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.stereotype.Component;

/** The `seed-demo` command: adds the demo roles and users once the application is up (password zen36.seed.demo-password, default 123456). */
@Component
class SeedDemoCommand implements ApplicationRunner {

    private final DemoUserSeeder seeder;
    private final String password;

    SeedDemoCommand(DemoUserSeeder seeder, @Value("${zen36.seed.demo-password:123456}") String password) {
        this.seeder = seeder;
        this.password = password;
    }

    @Override
    public void run(ApplicationArguments args) {
        if (args.getNonOptionArgs().contains("seed-demo")) {
            var created = seeder.seed(password);
            System.out.println(created.isEmpty() ? "Demo users already there." : "Demo users added: " + String.join(", ", created));
        }
    }
}
