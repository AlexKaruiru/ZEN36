package com.zen36.inventory.api;

import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import com.zen36.inventory.application.InventoryDtos.CreateItemRequest;
import com.zen36.inventory.application.InventorySetupService;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** Lists of this module that webhooks can fill. */
@Configuration(proxyBeanMethods = false)
class InventoryImports {

    @Bean
    ImportTarget itemsImport(InventorySetupService service, RowImport rows) { return ImportTarget.of("items", CreateItemRequest.class, rows, service::createItem); }
}
