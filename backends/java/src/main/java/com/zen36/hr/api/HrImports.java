package com.zen36.hr.api;

import com.zen36.hr.application.HrDtos.CreateEmployeeRequest;
import com.zen36.hr.application.HrSetupService;
import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** Lists of this module that webhooks can fill. */
@Configuration(proxyBeanMethods = false)
class HrImports {

    @Bean
    ImportTarget employeesImport(HrSetupService service, RowImport rows) { return ImportTarget.of("employees", CreateEmployeeRequest.class, rows, service::createEmployee); }
}
