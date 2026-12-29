package com.zen36.legal.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import com.zen36.legal.domain.LegalContract;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What legal adds to settings and to the list of things waiting for approval; the same as LegalModule in .NET. */
@Configuration(proxyBeanMethods = false)
class LegalParts implements ModuleParts {

    private static final int LONGEST_AHEAD = 365;

    @Bean
    static Live<LegalOptions> liveLegalOptions(Environment environment, SettingOverrides overrides) { return new Live<>(LegalOptions.class, "zen36.legal", environment, overrides); }

    @Override
    public String code() { return "legal"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.approval(LegalContract.RECORD_TYPE), SettingDefinition.account("Legal:FeesExpenseAccountCode", "Expense"), SettingDefinition.currency("Legal:CurrencyCode", "KES"),
            SettingDefinition.number("Legal:ReminderDays", LegalOptions.USUAL_DAYS, 1, LONGEST_AHEAD));
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(ApprovalNotice.of(LegalContract.class, "legal.contracts.approve", "/legal/contracts/:id", LegalContract.RECORD_TYPE, LegalContract::getNumber)
            .about(LegalContract::getCounterparty).amount(LegalContract::getValue, LegalContract::getCurrencyCode));
    }
}
