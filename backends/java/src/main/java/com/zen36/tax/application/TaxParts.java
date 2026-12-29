package com.zen36.tax.application;


import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What tax adds to the settings screen; the same as TaxModule in .NET. */
@Configuration(proxyBeanMethods = false)
class TaxParts implements ModuleParts {

    @Bean
    static Live<TaxOptions> liveTaxOptions(Environment environment, SettingOverrides overrides) { return new Live<>(TaxOptions.class, "zen36.tax", environment, overrides); }

    @Override
    public String code() { return "tax"; }

    @Override
    public List<SettingDefinition> settings() { return List.of(SettingDefinition.text("Tax:Pin", null, 20)); }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() { return List.of(); }
}
