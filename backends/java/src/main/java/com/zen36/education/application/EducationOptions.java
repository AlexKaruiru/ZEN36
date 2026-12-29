package com.zen36.education.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.education.domain.RankBy;

/**
 * zen36.education.*, the same as "Education" in .NET.
 *
 * @param receivableAccountCode control account in receivables for students
 * @param customerPrefix code of a student's customer = this + admission number
 */
public record EducationOptions(String currencyCode, String receivableAccountCode, String customerPrefix, RankBy rankBy) {

    public EducationOptions {
        currencyCode = clean(currencyCode);
        receivableAccountCode = clean(receivableAccountCode);
        customerPrefix = customerPrefix == null ? "S" : customerPrefix;
        rankBy = rankBy == null ? RankBy.Mean : rankBy;
    }

    boolean feesReady() { return currencyCode != null && receivableAccountCode != null; }
}
