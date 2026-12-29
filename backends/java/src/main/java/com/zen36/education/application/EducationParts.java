package com.zen36.education.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.domain.RankBy;
import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What the school pack adds to settings; the same as EducationModule in .NET. */
@Configuration(proxyBeanMethods = false)
class EducationParts implements ModuleParts {

    @Bean
    static Live<EducationOptions> liveEducationOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(EducationOptions.class, "zen36.education", environment, overrides);
    }

    @Override
    public String code() { return "edu"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.account("Education:ReceivableAccountCode", "Asset"), SettingDefinition.choice("Education:RankBy", RankBy.Mean));
    }
}
