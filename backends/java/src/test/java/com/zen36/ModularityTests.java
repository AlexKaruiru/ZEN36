package com.zen36;

import org.junit.jupiter.api.Test;
import org.springframework.modulith.core.ApplicationModules;

/** Java equivalent of Zen36.ArchitectureTests: fails if a module reaches into another module's internals. */
class ModularityTests {

    @Test
    void modulesRespectBoundaries() {
        ApplicationModules.of(Zen36Application.class).verify();
    }
}
