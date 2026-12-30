package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.notifications.PartyNames;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingOverrides;
import com.zen36.sales.domain.Delivery;
import com.zen36.sales.domain.SalesOrder;
import com.zen36.sales.domain.SalesQuote;
import com.zen36.sales.domain.SalesReturn;
import java.util.List;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;

/** What sales adds to settings, notifications and the waiting list; the same as SalesModule in .NET. */
@Configuration(proxyBeanMethods = false)
class SalesParts implements ModuleParts {

    @Bean
    static Live<SalesOptions> liveSalesOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(SalesOptions.class, "zen36.sales", environment, overrides);
    }

    @Override
    public String code() { return "sales"; }

    @Override
    public List<SettingDefinition> settings() {
        return List.of(SettingDefinition.approval(SalesQuote.RECORD_TYPE), SettingDefinition.approval(SalesOrder.RECORD_TYPE), SettingDefinition.approval(Delivery.RECORD_TYPE),
            SettingDefinition.approval(SalesReturn.RECORD_TYPE), SettingDefinition.account("Sales:CostOfSalesAccountCode", "Expense"),
            SettingDefinition.flag("Sales:CheckCredit", true), SettingDefinition.number("Sales:OverdueDaysAllowed", 30, 0, 3650), SettingDefinition.flag("Sales:ReserveStock", true));
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(
            ApprovalNotice.of(SalesQuote.class, "sales.orders.approve", "/sales/quotes/:id", SalesQuote.RECORD_TYPE, SalesQuote::getNumber)
                .about(SalesQuote::getCustomerName).amount(SalesQuote::getNetTotal, SalesQuote::getCurrencyCode),
            ApprovalNotice.of(SalesOrder.class, "sales.orders.approve", "/sales/sales-orders/:id", SalesOrder.RECORD_TYPE, SalesOrder::getNumber)
                .about(SalesOrder::getCustomerName).amount(SalesOrder::getNetTotal, SalesOrder::getCurrencyCode),
            ApprovalNotice.of(Delivery.class, "sales.deliveries.approve", "/sales/deliveries/:id", Delivery.RECORD_TYPE, Delivery::getNumber).about(Delivery::getOrderNumber),
            ApprovalNotice.of(SalesReturn.class, "sales.deliveries.approve", "/sales/returns/:id", SalesReturn.RECORD_TYPE, SalesReturn::getNumber)
                .about(PartyNames.CUSTOMER, SalesReturn::getCustomerCode));
    }
}
