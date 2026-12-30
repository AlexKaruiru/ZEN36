package com.zen36.ledger.api;

import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import com.zen36.ledger.application.LedgerDtos.CreateAccountRequest;
import com.zen36.ledger.application.LedgerServices;
import com.zen36.ledger.application.PayablesDtos.CreateSupplierRequest;
import com.zen36.ledger.application.PayablesService;
import com.zen36.ledger.application.ReceivablesDtos.CreateCustomerRequest;
import com.zen36.ledger.application.ReceivablesService;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** Lists of this module that webhooks can fill. */
@Configuration(proxyBeanMethods = false)
class LedgerImports {

    @Bean
    ImportTarget accountsImport(LedgerServices service, RowImport rows) { return ImportTarget.of("accounts", CreateAccountRequest.class, rows, service::createAccount); }

    @Bean
    ImportTarget customersImport(ReceivablesService service, RowImport rows) { return ImportTarget.of("customers", CreateCustomerRequest.class, rows, service::createCustomer); }

    @Bean
    ImportTarget suppliersImport(PayablesService service, RowImport rows) { return ImportTarget.of("suppliers", CreateSupplierRequest.class, rows, service::createSupplier); }
}
