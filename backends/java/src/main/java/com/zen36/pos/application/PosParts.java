package com.zen36.pos.application;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What point of sale adds to settings; the same as PosModule in .NET. */
@Configuration(proxyBeanMethods = false)
class PosParts implements ModuleParts {

    @Bean
    static Live<PosOptions> livePosOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(PosOptions.class, "zen36.pos", environment, overrides);
    }

    @Override
    public String code() { return "pos"; }

    /** Nothing in point of sale waits for a second person. */
    @Override
    public List<ApprovalNotice<?>> approvalNotices() { return List.of(); }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.account("Pos:RevenueAccountCode", "Income"), SettingDefinition.account("Pos:CostOfSalesAccountCode", "Expense"),
            SettingDefinition.account("Pos:CashOverShortAccountCode", "Expense", "Income"));
    }
}
