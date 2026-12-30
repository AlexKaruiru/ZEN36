package com.zen36.education.api;

import com.zen36.education.application.SchoolDtos.AdmitStudentRequest;
import com.zen36.education.application.StudentService;
import com.zen36.infrastructure.api.ImportTarget;
import com.zen36.infrastructure.api.RowImport;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** Lists of this module that webhooks can fill. */
@Configuration(proxyBeanMethods = false)
class EducationImports {

    @Bean
    ImportTarget studentsImport(StudentService service, RowImport rows) { return ImportTarget.of("students", AdmitStudentRequest.class, rows, service::admit); }
}
