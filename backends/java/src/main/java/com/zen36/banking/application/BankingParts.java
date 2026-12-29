package com.zen36.banking.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What the banking pack adds to settings; the same as BankingModule in .NET. */
@Configuration(proxyBeanMethods = false)
class BankingParts implements ModuleParts {

    @Bean
    static Live<BankingOptions> liveBankingOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(BankingOptions.class, "zen36.banking", environment, overrides);
    }

    @Override
    public String code() { return "bnk"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.text("Banking:SystemName", "Core banking", 50), SettingDefinition.text("Banking:DefaultCoreBranch", null, 20));
    }
}
