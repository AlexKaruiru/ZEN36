package com.zen36.crm.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What CRM adds to settings; the same as CrmModule in .NET. */
@Configuration(proxyBeanMethods = false)
class CrmParts implements ModuleParts {

    @Bean
    static Live<CrmOptions> liveCrmOptions(Environment environment, SettingOverrides overrides) { return new Live<>(CrmOptions.class, "zen36.crm", environment, overrides); }

    @Override
    public String code() { return "crm"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.currency("Crm:CurrencyCode", "KES"), SettingDefinition.number("Crm:UrgentResolveHours", 4, 1, 720), SettingDefinition.number("Crm:HighResolveHours", 8, 1, 720),
            SettingDefinition.number("Crm:NormalResolveHours", 24, 1, 720), SettingDefinition.number("Crm:LowResolveHours", 72, 1, 720));
    }
}
