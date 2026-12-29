package com.zen36.edms.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What document management adds to settings; the same as EdmsModule in .NET. */
@Configuration(proxyBeanMethods = false)
class EdmsParts implements ModuleParts {

    @Bean
    static Live<EdmsOptions> liveEdmsOptions(Environment environment, SettingOverrides overrides) { return new Live<>(EdmsOptions.class, "zen36.edms", environment, overrides); }

    @Override
    public String code() { return "edms"; }

    @Override
    public List<SettingDefinition> settings() { return List.of(SettingDefinition.number("Edms:MaxFileMegabytes", EdmsOptions.USUAL_MEGABYTES, 1, 100)); }
}
