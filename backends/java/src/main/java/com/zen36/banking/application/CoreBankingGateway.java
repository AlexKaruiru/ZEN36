package com.zen36.banking.application;

import com.zen36.banking.domain.AccessRequest;
import com.zen36.banking.domain.BnkErrors;
import com.zen36.infrastructure.settings.Live;
import org.springframework.stereotype.Component;

/** The link to the core banking system's user administration. One adapter per product (T24, Flexcube, Finacle, BR.NET...). */
interface CoreBankingGateway {

    boolean isOn();

    /** Applies the change in core banking and returns the core user id. coreUserId: null for a new user. A refusal is an Error's exception. */
    String apply(AccessRequest request, String coreUserId);

    /** Off or Simulate until an adapter is installed. */
    @Component
    class Configured implements CoreBankingGateway {

        private final Live<BankingOptions> options;

        Configured(Live<BankingOptions> options) { this.options = options; }

        @Override
        public boolean isOn() { return options.get().gateway().mode().equalsIgnoreCase("Simulate"); }

        @Override
        public String apply(AccessRequest request, String coreUserId) {
            if (!isOn()) {
                throw BnkErrors.GATEWAY_OFF.toException();
            }
            return coreUserId == null ? "SIM-" + request.getStaffCode() : coreUserId;
        }
    }
}
