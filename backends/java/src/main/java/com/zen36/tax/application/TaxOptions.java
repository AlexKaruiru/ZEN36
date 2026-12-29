package com.zen36.tax.application;


import java.util.List;

/**
 * zen36.tax.*: pin (of the business), exemptTaxCodes (tax codes that mean exempt, not zero-rated), etims.mode Off or Simulate,
 * etims.maxAttempts. Same as "Tax" in .NET.
 */
public record TaxOptions(String pin, List<String> exemptTaxCodes, Etims etims) {

    public record Etims(String mode, Integer maxAttempts) {

        public Etims {
            mode = mode == null ? "Off" : mode;
            maxAttempts = maxAttempts == null ? 5 : maxAttempts;
        }
    }

    public TaxOptions {
        pin = pin == null ? "" : pin;
        exemptTaxCodes = exemptTaxCodes == null ? List.of("E") : exemptTaxCodes;
        etims = etims == null ? new Etims(null, null) : etims;
    }
}
