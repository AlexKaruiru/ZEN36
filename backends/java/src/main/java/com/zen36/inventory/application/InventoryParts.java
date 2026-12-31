package com.zen36.inventory.application;


import com.zen36.infrastructure.modularity.ModuleParts;
import com.zen36.infrastructure.notifications.ApprovalNotice;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.infrastructure.settings.SettingChoices;
import com.zen36.infrastructure.settings.SettingDefinition;
import com.zen36.infrastructure.settings.SettingKind;
import com.zen36.infrastructure.settings.SettingOverrides;
import com.zen36.inventory.domain.Offer;
import com.zen36.inventory.domain.StockDocument;
import com.zen36.inventory.domain.StockDocumentKind;
import com.zen36.inventory.domain.Warehouse;
import java.util.Arrays;
import java.util.List;
import java.util.stream.Stream;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.env.Environment;
import org.springframework.stereotype.Component;

/** What inventory adds to settings, notifications and the waiting list; the same as InventoryModule in .NET. */
@Configuration(proxyBeanMethods = false)
class InventoryParts implements ModuleParts {

    @Bean
    static Live<InventoryOptions> liveInventoryOptions(Environment environment, SettingOverrides overrides) {
        return new Live<>(InventoryOptions.class, "zen36.inventory", environment, overrides);
    }

    @Override
    public String code() { return "inv"; }

    @Override
    public List<SettingDefinition> settings() {
        var documents = Arrays.stream(StockDocumentKind.values()).filter(k -> k != StockDocumentKind.CostChange).map(StockDocumentKind::recordType);
        return Stream.concat(documents, Stream.of(Offer.RECORD_TYPE)).map(SettingDefinition::approval).toList();
    }

    @Override
    public List<ApprovalNotice<?>> approvalNotices() {
        return List.of(ApprovalNotice.of(StockDocument.class, "inv.documents.approve", "/inv/stock-documents/:id", null, StockDocument::getNumber)
            .typed(d -> d.getKind().recordType()).about(StockDocument::getWarehouseCode),
            ApprovalNotice.of(Offer.class, "inv.documents.approve", "/inv/offers/:id", Offer.RECORD_TYPE, Offer::getCode).about(Offer::getName));
    }

    /** For settings that name a warehouse, such as a till's. */
    @Component
    static class Warehouses implements SettingChoices {
        private final Store store;

        Warehouses(Store store) { this.store = store; }

        @Override
        public SettingKind kind() { return SettingKind.Warehouse; }

        @Override
        public List<Choice> list() {
            return store.list(Warehouse.class, "select w from Warehouse w where w.isActive = true and w.isTransit = false order by w.code").stream().map(w -> new Choice(w.getCode(), w.getName(), null)).toList();
        }
    }
}
