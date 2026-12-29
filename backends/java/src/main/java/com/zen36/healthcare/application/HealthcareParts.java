package com.zen36.healthcare.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What the hospital pack adds to settings; the same as HealthcareModule in .NET. */
@Configuration(proxyBeanMethods = false)
class HealthcareParts implements ModuleParts {

    @Bean
    static Live<HealthcareOptions> liveHealthcareOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(HealthcareOptions.class, "zen36.healthcare", environment, overrides);
    }

    @Override
    public String code() { return "hms"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.account("Healthcare:ReceivableAccountCode", "Asset"), SettingDefinition.warehouse("Healthcare:PharmacyWarehouseCode"),
            SettingDefinition.account("Healthcare:DrugCostAccountCode", "Expense"));
    }
}
