package com.zen36.identity.application;

import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingOverrides;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

@Configuration(proxyBeanMethods = false)
class IamOptionsConfig {

    @Bean
    Live<NotificationOptions> liveNotificationOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(NotificationOptions.class, "zen36.notifications", environment, overrides);
    }

    @Bean
    Live<MailOptions> liveMailOptions(Environment environment, SettingOverrides overrides) { return new Live<>(MailOptions.class, "zen36.mail", environment, overrides); }

    @Bean
    Live<IamOptions> liveIamOptions(Environment environment, SettingOverrides overrides) { return new Live<>(IamOptions.class, "zen36.iam", environment, overrides); }
}
