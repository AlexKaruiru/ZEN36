package com.zen36.infrastructure.modularity;

import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;
import org.springframework.orm.jpa.persistenceunit.ManagedClassNameFilter;

/** Leaves the entities of switched-off modules out: their tables are not there. */
@Configuration(proxyBeanMethods = false)
class EntityFilterConfig {

    @Bean
    static ManagedClassNameFilter entitiesOfSwitchedOnModules(Environment environment) { return new SwitchedOn(environment)::includes; }
}
