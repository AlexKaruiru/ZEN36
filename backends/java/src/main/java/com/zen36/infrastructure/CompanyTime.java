package com.zen36.infrastructure;

import com.zen36.sharedkernel.BusinessTime;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;

/** Hands the company's time zone to {@link BusinessTime} when the application starts. */
@Component
class CompanyTime {
    CompanyTime(@Value("${zen36.company.time-zone:}") String zone) { BusinessTime.use(zone); }
}
