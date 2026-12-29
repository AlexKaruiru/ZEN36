package com.zen36.healthcare.api;

import com.zen36.healthcare.application.*;
import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.ClaimStatus;
import com.zen36.healthcare.domain.Department;
import com.zen36.healthcare.domain.VisitStage;
import com.zen36.infrastructure.security.RequirePermission;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The hospital routes of the contract. */
public final class HealthcareControllers {

    private HealthcareControllers() { }

    @RestController
    @RequestMapping("/api/v1/hms")
    public static class HospitalSetup {

        private final HospitalSetupService setup;
        private final HospitalDeskService desk;

        public HospitalSetup(HospitalSetupService setup, HospitalDeskService desk) {
            this.setup = setup;
            this.desk = desk;
        }

        /** Lists to choose from, for people who may not open the screens they come from. Each only for who needs it. */
        @GetMapping("/choices")
        @RequirePermission("hms.patients.view")
        public HospitalChoicesDto choices() { return desk.choices(); }

        @PutMapping("/payers/{code}")
        @RequirePermission("hms.setup.manage")
        public PayerDto updatePayer(@PathVariable String code, @Valid @RequestBody UpdatePayerRequest request) { return setup.updatePayer(code, request); }

        @PutMapping("/wards/{code}")
        @RequirePermission("hms.setup.manage")
        public WardDto updateWard(@PathVariable String code, @Valid @RequestBody UpdateWardRequest request) { return setup.updateWard(code, request); }

        /** Who is in which bed now. */
        @GetMapping("/wards/patients")
        @RequirePermission({"hms.wards", "hms.clinical"})
        public List<InpatientDto> inpatients() { return desk.inpatients(); }

        @GetMapping("/payers")
        @RequirePermission("hms.patients.view")
        public List<PayerDto> payers() { return setup.listPayers(); }

        @PostMapping("/payers")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.setup.manage")
        public PayerDto createPayer(@Valid @RequestBody CreatePayerRequest request) { return setup.createPayer(request); }

        @GetMapping("/services")
        @RequirePermission("hms.patients.view")
        public List<ServiceDto> services(@RequestParam(required = false) Department department) { return setup.listServices(department); }

        @PostMapping("/services")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.setup.manage")
        public ServiceDto createService(@Valid @RequestBody CreateServiceRequest request) { return setup.createService(request); }

        @PutMapping("/services/{code}")
        @RequirePermission("hms.setup.manage")
        public ServiceDto updateService(@PathVariable String code, @Valid @RequestBody UpdateServiceRequest request) { return setup.updateService(code, request); }

        /** A payer's own rate for the service, or excluded (the patient pays); price null and not excluded removes it. */
        @PutMapping("/services/{code}/payer-price")
        @RequirePermission("hms.setup.manage")
        public ServiceDto setPayerPrice(@PathVariable String code, @Valid @RequestBody SetPayerPriceRequest request) { return setup.setPayerPrice(code, request); }

        @GetMapping("/wards")
        @RequirePermission("hms.patients.view")
        public List<WardDto> wards() { return setup.listWards(); }

        @PostMapping("/wards")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.setup.manage")
        public WardDto createWard(@Valid @RequestBody CreateWardRequest request) { return setup.createWard(request); }
    }

    @RestController
    @RequestMapping("/api/v1/hms/patients")
    public static class Patients {

        private final PatientService patients;
        private final HospitalDeskService desk;

        public Patients(PatientService patients, HospitalDeskService desk) {
            this.patients = patients;
            this.desk = desk;
        }

        @GetMapping
        @RequirePermission("hms.patients.view")
        public List<PatientDto> search(@RequestParam(required = false) String q) { return patients.search(q); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.patients.manage")
        public PatientDto register(@Valid @RequestBody RegisterPatientRequest request) { return patients.register(request); }

        @GetMapping("/{patientNo}")
        @RequirePermission("hms.patients.view")
        public PatientDto get(@PathVariable String patientNo) { return patients.get(patientNo); }

        @PutMapping("/{patientNo}")
        @RequirePermission("hms.patients.manage")
        public PatientDto update(@PathVariable String patientNo, @Valid @RequestBody UpdatePatientRequest request) { return patients.update(patientNo, request); }

        /** Every visit, the latest first; the diagnosis only for clinicians. */
        @GetMapping("/{patientNo}/visits")
        @RequirePermission("hms.patients.view")
        public List<PatientVisitDto> visits(@PathVariable String patientNo) { return desk.visitsOf(patientNo); }

        @PutMapping("/{patientNo}/cover")
        @RequirePermission("hms.patients.manage")
        public PatientDto cover(@PathVariable String patientNo, @Valid @RequestBody SetCoverRequest request) { return patients.setCover(patientNo, request); }

        @PostMapping("/{patientNo}/death")
        @RequirePermission("hms.patients.manage")
        public PatientDto death(@PathVariable String patientNo, @RequestParam LocalDate on) { return patients.recordDeath(patientNo, on); }
    }

    @RestController
    @RequestMapping("/api/v1/hms/appointments")
    public static class Appointments {

        private final AppointmentService appointments;

        public Appointments(AppointmentService appointments) { this.appointments = appointments; }

        @GetMapping
        @RequirePermission("hms.patients.view")
        public List<AppointmentDto> list(@RequestParam LocalDate date, @RequestParam(required = false) LocalDate to, @RequestParam(required = false) String clinician) {
            return appointments.list(date, to, clinician);
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.appointments")
        public AppointmentDto book(@Valid @RequestBody BookAppointmentRequest request) { return appointments.book(request); }

        /** The patient arrived: opens (or joins) their visit. */
        @PostMapping("/{id}/arrive")
        @RequirePermission("hms.patients.manage")
        public AppointmentDto arrive(@PathVariable UUID id, @RequestParam(required = false) String payer) { return appointments.arrive(id, payer); }

        @PostMapping("/{id}/cancel")
        @RequirePermission("hms.appointments")
        public AppointmentDto cancel(@PathVariable UUID id, @RequestParam(defaultValue = "false") boolean noShow) { return appointments.close(id, noShow); }
    }

    @RestController
    @RequestMapping("/api/v1/hms/visits")
    public static class Visits {

        private final VisitService visits;
        private final OrderService orders;
        private final HospitalBillingService billing;
        private final HospitalDeskService desk;

        public Visits(VisitService visits, OrderService orders, HospitalBillingService billing, HospitalDeskService desk) {
            this.visits = visits;
            this.orders = orders;
            this.billing = billing;
            this.desk = desk;
        }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.patients.manage")
        public VisitDto open(@Valid @RequestBody OpenVisitRequest request) { return visits.open(request); }

        @GetMapping("/queue")
        @RequirePermission("hms.patients.view")
        public List<QueueEntryDto> queue(@RequestParam(required = false) VisitStage stage) { return visits.queue(stage); }

        /** Visits billed (closed) from..to. */
        @GetMapping("/billed")
        @RequirePermission("hms.billing")
        public List<BilledVisitDto> billed(@RequestParam LocalDate from, @RequestParam LocalDate to) { return desk.billed(from, to); }

        /** The visit; the medical record in it only for clinicians, charges also for billing. */
        @GetMapping("/{visitNo}")
        @RequirePermission("hms.patients.view")
        public VisitDto get(@PathVariable String visitNo) { return visits.get(visitNo); }

        @PostMapping("/{visitNo}/stage")
        @RequirePermission({"hms.patients.manage", "hms.triage", "hms.clinical", "hms.lab", "hms.pharmacy", "hms.wards", "hms.billing"})
        public VisitDto move(@PathVariable String visitNo, @RequestParam VisitStage stage) { return visits.move(visitNo, stage); }

        @PutMapping("/{visitNo}/pre-auth")
        @RequirePermission("hms.billing")
        public VisitDto preAuth(@PathVariable String visitNo, @RequestParam(required = false) String number) { return visits.setPreAuth(visitNo, number); }

        @PostMapping("/{visitNo}/vitals")
        @RequirePermission("hms.triage")
        public VisitDto vitals(@PathVariable String visitNo, @Valid @RequestBody VitalsRequest request) { return visits.takeVitals(visitNo, request); }

        @PostMapping("/{visitNo}/notes")
        @RequirePermission("hms.clinical")
        public VisitDto note(@PathVariable String visitNo, @Valid @RequestBody NoteRequest request) { return visits.addNote(visitNo, request); }

        @PostMapping("/{visitNo}/diagnoses")
        @RequirePermission("hms.clinical")
        public VisitDto diagnose(@PathVariable String visitNo, @Valid @RequestBody DiagnosisRequest request) { return visits.addDiagnosis(visitNo, request); }

        @PostMapping("/{visitNo}/orders")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("hms.clinical")
        public OrderDto order(@PathVariable String visitNo, @Valid @RequestBody OrderRequest request) { return orders.order(visitNo, request); }

        @PostMapping("/{visitNo}/admit")
        @RequirePermission("hms.wards")
        public VisitDto admit(@PathVariable String visitNo, @Valid @RequestBody AdmitRequest request) { return visits.admit(visitNo, request); }

        @PostMapping("/{visitNo}/discharge")
        @RequirePermission("hms.wards")
        public VisitDto discharge(@PathVariable String visitNo) { return visits.discharge(visitNo); }

        @GetMapping("/{visitNo}/bill")
        @RequirePermission("hms.billing")
        public BillDto bill(@PathVariable String visitNo) { return billing.get(visitNo); }

        /** Opens a billed visit again when finance rejected an invoice of it, to correct the charges and bill once more. */
        @PostMapping("/{visitNo}/reopen")
        @RequirePermission("hms.billing")
        public BillDto reopen(@PathVariable String visitNo) { return billing.reopen(visitNo); }

        /** Invoices the patient's and the payer's shares through AR and closes the visit. Safe to retry. */
        @PostMapping("/{visitNo}/bill")
        @RequirePermission("hms.billing")
        public BillDto billNow(@PathVariable String visitNo) { return billing.bill(visitNo); }
    }

    @RestController
    @RequestMapping("/api/v1/hms/orders")
    public static class Orders {

        private final OrderService orders;

        public Orders(OrderService orders) { this.orders = orders; }

        @GetMapping("/worklist")
        @RequirePermission({"hms.lab", "hms.lab.verify", "hms.pharmacy", "hms.clinical"})
        public List<WorklistEntryDto> worklist(@RequestParam Department department) { return orders.worklist(department); }

        @PostMapping("/{id}/result")
        @RequirePermission("hms.lab")
        public OrderDto result(@PathVariable UUID id, @Valid @RequestBody ResultRequest request) { return orders.recordResult(id, request); }

        @PostMapping("/{id}/verify")
        @RequirePermission("hms.lab.verify")
        public OrderDto verify(@PathVariable UUID id) { return orders.verify(id); }

        @PostMapping("/{id}/dispense")
        @RequirePermission("hms.pharmacy")
        public OrderDto dispense(@PathVariable UUID id) { return orders.dispense(id); }

        @PostMapping("/{id}/done")
        @RequirePermission("hms.clinical")
        public OrderDto done(@PathVariable UUID id) { return orders.done(id); }

        @PostMapping("/{id}/cancel")
        @RequirePermission("hms.clinical")
        public OrderDto cancel(@PathVariable UUID id) { return orders.cancel(id); }
    }

    @RestController
    @RequestMapping("/api/v1/hms/claims")
    public static class Claims {

        private final HospitalBillingService billing;

        public Claims(HospitalBillingService billing) { this.billing = billing; }

        @GetMapping
        @RequirePermission("hms.claims")
        public List<ClaimDto> list(@RequestParam(required = false) String payer, @RequestParam LocalDate from, @RequestParam LocalDate to,
            @RequestParam(required = false) ClaimStatus status) { return billing.claims(payer, from, to, status); }

        @PostMapping("/submit")
        @RequirePermission("hms.claims")
        public ClaimSubmissionDto submit(@Valid @RequestBody SubmitClaimsRequest request) { return billing.submitClaims(request); }
    }
}
