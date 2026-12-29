package com.zen36.ledger.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingOverrides;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

@Configuration(proxyBeanMethods = false)
class LedgerOptionsConfig {

    @Bean
    Live<LedgerOptions> liveLedgerOptions(Environment environment, SettingOverrides overrides) { return new Live<>(LedgerOptions.class, "zen36.ledger", environment, overrides); }
}
