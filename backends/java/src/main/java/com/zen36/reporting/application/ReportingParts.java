package com.zen36.reporting.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** Reporting has nothing on the settings screen; the same as ReportingModule in .NET. */
@Configuration(proxyBeanMethods = false)
class ReportingParts implements ModuleParts {

    @Bean
    static Live<ReportingOptions> liveReportingOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(ReportingOptions.class, "zen36.reporting", environment, overrides);
    }

    @Override
    public String code() { return "rpt"; }

    @Override
    public List<SettingDefinition> settings() { return List.of(); }
}
