package com.zen36.healthcare.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

/**
 * zen36.healthcare.*, the same as "Healthcare" in .NET.
 *
 * @param receivableAccountCode control account in receivables for patients and payers
 * @param patientPrefix code of a patient's customer = this + patient number
 * @param payerPrefix code of a payer's customer = this + payer code
 * @param cashPayerCode visits without a payer are cash; this payer is made with the first one
 * @param pharmacyWarehouseCode where drugs are dispensed from
 * @param drugCostAccountCode debited with the cost of the drugs dispensed
 */
public record HealthcareOptions(String currencyCode, String receivableAccountCode, String patientPrefix, String payerPrefix, String cashPayerCode, String pharmacyWarehouseCode,
                                String drugCostAccountCode) {

    public HealthcareOptions {
        currencyCode = clean(currencyCode);
        receivableAccountCode = clean(receivableAccountCode);
        patientPrefix = patientPrefix == null ? "P" : patientPrefix;
        payerPrefix = payerPrefix == null ? "PY-" : payerPrefix;
        cashPayerCode = cashPayerCode == null ? "CASH" : code(cashPayerCode);
        pharmacyWarehouseCode = clean(pharmacyWarehouseCode);
        drugCostAccountCode = clean(drugCostAccountCode);
    }

    boolean billingReady() { return currencyCode != null && receivableAccountCode != null; }

    boolean pharmacyReady() { return pharmacyWarehouseCode != null && drugCostAccountCode != null; }
}
