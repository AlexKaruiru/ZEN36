package com.zen36;

import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;

/** Java counterpart of Zen36.Host. Each sub-package (ledger, hr, ...) is one Spring Modulith module. */
@SpringBootApplication
public class Zen36Application {

    public static void main(String[] args) {
        SpringApplication.run(Zen36Application.class, args);
    }
}
