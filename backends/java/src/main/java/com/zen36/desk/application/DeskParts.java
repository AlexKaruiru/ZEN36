package com.zen36.desk.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What staff tickets add to settings; the same as DeskModule in .NET. */
@Configuration(proxyBeanMethods = false)
class DeskParts implements ModuleParts {

    @Bean
    static Live<DeskOptions> liveDeskOptions(Environment environment, SettingOverrides overrides) { return new Live<>(DeskOptions.class, "zen36.desk", environment, overrides); }

    @Override
    public String code() { return "desk"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.number("Desk:AutoCloseDays", DeskOptions.USUAL_DAYS, 0, 365), SettingDefinition.number("Desk:MaxFileMegabytes", DeskOptions.USUAL_MEGABYTES, 1, 90));
    }
}
