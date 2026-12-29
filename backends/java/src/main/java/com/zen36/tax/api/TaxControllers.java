package com.zen36.tax.api;


import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.tax.application.EtimsService;
import com.zen36.tax.application.TaxComplianceService;
import com.zen36.tax.application.TaxDtos.*;
import com.zen36.tax.domain.CertificateDirection;
import com.zen36.tax.domain.EtimsStatus;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The 20 tax routes of the contract, the same as the controllers of Zen36.Modules.Tax. */
public final class TaxControllers {

    private TaxControllers() { }

    /** Monthly obligations, the filing calendar, returns (prepare, file, pay) and withholding certificates. */
    @RestController
    @RequestMapping("/api/v1/tax")
    public static class Tax {

        private final TaxComplianceService tax;

        public Tax(TaxComplianceService tax) { this.tax = tax; }

        @GetMapping("/obligations")
        @RequirePermission("tax.view")
        public List<ObligationDto> obligations() { return tax.obligations(); }

        @PostMapping("/obligations")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("tax.manage")
        public ObligationDto createObligation(@Valid @RequestBody CreateObligationRequest request) { return tax.createObligation(request); }

        @PutMapping("/obligations/{code}")
        @RequirePermission("tax.manage")
        public ObligationDto updateObligation(@PathVariable String code, @Valid @RequestBody UpdateObligationRequest request) { return tax.updateObligation(code, request); }

        /** Adds the usual Kenyan monthly obligations that are missing; check the due days against KRA and adjust. */
        @PostMapping("/obligations/kenya-defaults")
        @RequirePermission("tax.manage")
        public List<ObligationDto> kenyaDefaults(@RequestParam(required = false) LocalDate startsOn) { return tax.addKenyaDefaults(startsOn); }

        @GetMapping("/calendar")
        @RequirePermission("tax.view")
        public List<CalendarEntryDto> calendar(@RequestParam(required = false) Integer year) { return tax.calendar(year); }

        @GetMapping("/returns")
        @RequirePermission("tax.view")
        public List<TaxReturnDto> returns(@RequestParam(defaultValue = "0") int year) { return tax.returns(year); }

        @PostMapping("/returns")
        @RequirePermission("tax.returns.prepare")
        public TaxReturnDto prepare(@Valid @RequestBody PrepareReturnRequest request) { return tax.prepare(request); }

        @GetMapping("/returns/{code}/{year}/{month}")
        @RequirePermission("tax.view")
        public TaxReturnDto getReturn(@PathVariable String code, @PathVariable int year, @PathVariable int month) { return tax.getReturn(code, year, month); }

        /** The posted invoices and bills behind a VAT return. */
        @GetMapping("/returns/{code}/{year}/{month}/documents")
        @RequirePermission("tax.view")
        public List<ReturnDocumentDto> returnDocuments(@PathVariable String code, @PathVariable int year, @PathVariable int month) { return tax.returnDocuments(code, year, month); }

        /** What payroll owes for this tax and month, to start a return that is entered by hand. */
        @GetMapping("/returns/{code}/{year}/{month}/payroll-amount")
        @RequirePermission("tax.returns.prepare")
        public PayrollAmountDto payrollAmount(@PathVariable String code, @PathVariable int year, @PathVariable int month) { return tax.payrollAmount(code, year, month); }

        @PostMapping("/returns/{code}/{year}/{month}/file")
        @RequirePermission("tax.returns.file")
        public TaxReturnDto file(@PathVariable String code, @PathVariable int year, @PathVariable int month, @Valid @RequestBody FileReturnRequest request) {
            return tax.file(code, year, month, request);
        }

        @PostMapping("/returns/{code}/{year}/{month}/pay")
        @RequirePermission("tax.returns.file")
        public TaxReturnDto pay(@PathVariable String code, @PathVariable int year, @PathVariable int month, @Valid @RequestBody PayReturnRequest request) {
            return tax.pay(code, year, month, request);
        }

        @GetMapping("/certificates")
        @RequirePermission("tax.view")
        public List<CertificateDto> certificates(@RequestParam(defaultValue = "0") int year, @RequestParam(required = false) Integer month,
                                                 @RequestParam(required = false) CertificateDirection direction) { return tax.certificates(year, month, direction); }

        @PostMapping("/certificates")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("tax.manage")
        public CertificateDto addCertificate(@Valid @RequestBody CreateCertificateRequest request) { return tax.addCertificate(request); }

        /** For one entered wrongly: it no longer counts, the record stays. */
        @PostMapping("/certificates/{id}/void")
        @RequirePermission("tax.manage")
        public CertificateDto voidCertificate(@PathVariable UUID id, @RequestBody VoidCertificateRequest request) { return tax.voidCertificate(id, request); }
    }

    /** Sales invoices to the tax authority's e-invoicing (KRA eTIMS). */
    @RestController
    @RequestMapping("/api/v1/tax/etims")
    public static class Etims {

        private final EtimsService etims;

        public Etims(EtimsService etims) { this.etims = etims; }

        @GetMapping
        @RequirePermission("tax.view")
        public List<EtimsDocumentDto> list(@RequestParam(required = false) EtimsStatus status, @RequestParam(required = false) LocalDate from,
                                           @RequestParam(required = false) LocalDate to) { return etims.list(status, from, to); }

        @GetMapping("/setup")
        @RequirePermission("tax.view")
        public EtimsSetupDto setup() { return etims.setup(); }

        /** Gives documents that failed as often as allowed a fresh set of attempts; send them after that. */
        @PostMapping("/retry")
        @RequirePermission("tax.etims.send")
        public EtimsRetryResultDto retry() { return etims.retry(); }

        @PostMapping("/queue")
        @RequirePermission("tax.etims.send")
        public EtimsQueueResultDto queue(@Valid @RequestBody QueueEtimsRequest request) { return etims.queue(request); }

        @PostMapping("/send")
        @RequirePermission("tax.etims.send")
        public EtimsSendResultDto send() { return etims.send(); }
    }
}
