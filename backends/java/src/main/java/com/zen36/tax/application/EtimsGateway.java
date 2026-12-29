package com.zen36.tax.application;


import com.zen36.infrastructure.settings.Live;
import com.zen36.tax.domain.TaxErrors;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;
import org.springframework.stereotype.Component;

/** The tax authority's e-invoicing system (KRA eTIMS OSCU/VSCU in Kenya). A refusal is thrown. */
public interface EtimsGateway {

    record InvoiceLine(String description, String taxCode, BigDecimal taxRate, BigDecimal net, BigDecimal tax) { }

    record Invoice(String sellerPin, String number, LocalDate date, String customerName, String customerPin, List<InvoiceLine> lines) { }

    record Receipt(String controlNumber, String signature) { }

    boolean enabled();

    /** For testing: control numbers are made up and nothing reaches the tax authority. */
    boolean simulated();

    Receipt send(Invoice invoice);

    /** Mode Off: nothing is sent. Mode Simulate: made-up control numbers for testing. Live OSCU/VSCU is not built yet. */
    @Component
    class Configured implements EtimsGateway {

        private final AtomicInteger counter = new AtomicInteger();
        private final Live<TaxOptions> options;

        Configured(Live<TaxOptions> options) { this.options = options; }

        @Override
        public boolean enabled() { return "Simulate".equalsIgnoreCase(options.get().etims().mode()); }

        @Override
        public boolean simulated() { return enabled(); } // the only way of sending there is today

        @Override
        public Receipt send(Invoice invoice) {
            if (!enabled()) {
                throw TaxErrors.ETIMS_OFF.toException();
            }
            return new Receipt("SIM-%s-%06d".formatted(invoice.date().format(DateTimeFormatter.BASIC_ISO_DATE), counter.incrementAndGet()), "SIMULATED-" + invoice.number());
        }
    }
}
