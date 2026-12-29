package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.found;
import static com.zen36.healthcare.application.HospitalRecords.now;
import static com.zen36.healthcare.application.HospitalRecords.sum;
import static com.zen36.healthcare.application.HospitalRecords.today;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.math.BigDecimal;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Visits: the queue, triage, the clinical record and the wards. */
@Service
@Transactional
public class VisitService {

    private static final DateTimeFormatter DAY = DateTimeFormatter.ofPattern("yyMMdd");

    private final Store store;
    private final HospitalRecords records;
    private final DocumentNumbers numbers;
    private final Live<HealthcareOptions> options;

    VisitService(Store store, HospitalRecords records, DocumentNumbers numbers, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.numbers = numbers;
        this.options = options;
    }

    /** One open at a time. A payer other than cash needs the patient's cover, valid today. */
    public VisitDto open(OpenVisitRequest r) {
        numbers.lock("hms.visits");
        var patient = records.patient(r.patientNo());
        if (!patient.isAlive()) {
            throw HmsErrors.rule("patient_deceased", "Patient " + patient.getPatientNo() + " is recorded as deceased.").toException();
        }
        var open = records.openVisitOf(patient);
        if (open != null) {
            throw HmsErrors.rule("visit_open", "Patient " + patient.getPatientNo() + " already has visit " + open.getVisitNo() + " open.").toException();
        }
        var payer = payerOf(r);
        var prefix = "V" + DAY.format(today()) + "-";
        var count = store.list(String.class, "select v.visitNo from Visit v where v.visitNo like concat(?1, '%')", prefix).size();
        var visit = new Visit(prefix + "%04d".formatted(count + 1), patient.getId(), payer.getCode(), payer.isCash() ? null : memberNo(patient, payer), r.branch(), now());
        visit.setPreAuth(r.preAuthNo());
        store.add(visit);
        store.flushOr(HmsErrors.exists("Visit", visit.getVisitNo()));
        return dto(visit);
    }

    private Payer payerOf(OpenVisitRequest r) {
        var cash = options.get().cashPayerCode();
        var code = clean(r.payerCode()) == null ? cash : code(r.payerCode());
        var payer = records.payer(code);
        if (payer == null && code.equals(cash)) {
            payer = new Payer(cash, "Cash", PayerKind.Cash, BigDecimal.ZERO, false); // there from the first cash visit
            store.add(payer);
            store.flush();
        }
        return found(payer != null && payer.isActive() ? payer : null, "Active payer", code);
    }

    private static String memberNo(Patient patient, Payer payer) {
        var cover = patient.cover(payer.getCode());
        if (cover == null || !cover.validOn(today())) {
            throw HmsErrors.rule("no_cover", "Patient " + patient.getPatientNo() + " has no valid " + payer.getCode() + " cover today.").toException();
        }
        return cover.getMemberNo();
    }

    @Transactional(readOnly = true)
    public VisitDto get(String visitNo) { return dto(records.visit(visitNo)); }

    /** Open visits waiting at a stage (all stages when null), oldest first, within the user's branches. */
    @Transactional(readOnly = true)
    public List<QueueEntryDto> queue(VisitStage stage) {
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.closedAt is null order by v.startedAt")).stream().filter(v -> stage == null || v.getStage() == stage).toList();
        var patients = records.patientsOf(visits);
        var pending = records.pendingOrders(visits);
        return visits.stream().map(v -> {
            var p = patients.get(v.getPatientId());
            return new QueueEntryDto(v.getVisitNo(), p.getPatientNo(), p.fullName(), p.getGender(), v.getStage(), v.getPayerCode(), v.getStartedAt(), pending.getOrDefault(v.getId(), 0L).intValue(),
                v.inBed());
        }).toList();
    }

    private VisitDto change(String visitNo, Consumer<Visit> change) {
        var visit = records.lockedOpenVisit(visitNo);
        change.accept(visit);
        store.flush();
        return dto(visit);
    }

    public VisitDto move(String visitNo, VisitStage stage) { return change(visitNo, v -> v.moveTo(stage)); }

    public VisitDto setPreAuth(String visitNo, String number) { return change(visitNo, v -> v.setPreAuth(number)); }

    public VisitDto takeVitals(String visitNo, VitalsRequest r) {
        return change(visitNo, v -> {
            store.add(new Vitals(v.getId(), new Vitals.Readings(r.temperatureC(), r.pulse(), r.systolic(), r.diastolic(), r.respiratoryRate(), r.spO2(), r.weightKg(), r.heightCm()),
                CurrentUser.userName(), now()));
            if (v.getStage() == VisitStage.Triage) {
                v.moveTo(VisitStage.Consultation);
            }
        });
    }

    public VisitDto addNote(String visitNo, NoteRequest r) { return change(visitNo, v -> store.add(new ClinicalNote(v.getId(), r.kind(), r.text(), CurrentUser.userName(), now()))); }

    /** Also after the visit was billed. The first one is the primary one until another is said to be. */
    public VisitDto addDiagnosis(String visitNo, DiagnosisRequest r) {
        var found = records.lockedVisit(visitNo);
        var diagnosis = new Diagnosis(found.getId(), r.icd10Code(), r.description(), CurrentUser.userName());
        var others = store.list(Diagnosis.class, "select d from Diagnosis d where d.visitId = ?1", found.getId());
        if (others.stream().anyMatch(d -> d.getIcd10Code().equals(diagnosis.getIcd10Code()))) {
            throw HmsErrors.exists("Diagnosis", diagnosis.getIcd10Code()).toException();
        }
        diagnosis.setPrimary(r.primary() || others.isEmpty());
        if (diagnosis.isPrimary()) {
            others.forEach(d -> d.setPrimary(false));
        }
        store.add(diagnosis);
        store.flush();
        return dto(found);
    }

    // ---- Wards

    /** Into a ward bed (a free one when none is given), or from one bed into another; the ward's gender must match. */
    public VisitDto admit(String visitNo, AdmitRequest r) {
        var visit = records.findVisit(visitNo);
        found(visit != null && visit.isOpen() ? visit : null, "Open visit", visitNo);
        store.lock(Visit.class, visit.getId());
        var ward = store.byCode(Ward.class, code(r.wardCode()));
        found(ward != null && CurrentUser.get().seesUnit(ward.getBranch()) ? ward : null, "Ward", r.wardCode());
        if (ward.getGender() != null && !ward.getGender().equals(store.find(Patient.class, visit.getPatientId()).getGender())) {
            throw HmsErrors.invalid("Ward " + ward.getCode() + " is for gender " + ward.getGender() + " only.").toException();
        }
        store.lock(Ward.class, ward.getId()); // two at once do not get the same bed
        var taken = records.inBeds().stream().filter(v -> ward.getId().equals(v.getWardId()) && !v.getId().equals(visit.getId())).map(Visit::getBedNo).collect(Collectors.toSet());
        visit.admit(ward.getId(), ward.bed(r.bedNo(), taken), now());
        store.flush();
        return dto(visit);
    }

    /** Charges the bed days (nights, at least one) at the rate of the ward the patient is in now. */
    public VisitDto discharge(String visitNo) {
        var visit = records.findVisit(visitNo);
        found(visit != null && visit.isOpen() && visit.inBed() ? visit : null, "Visit with a patient in a bed", visitNo);
        store.lock(Visit.class, visit.getId());
        var service = records.service(store.find(Ward.class, visit.getWardId()).getBedServiceCode());
        records.charge(visit, service, null, BigDecimal.valueOf(visit.bedDays(today())));
        visit.discharge(now());
        store.flush();
        return dto(visit);
    }

    // ---- What the user may see of it

    /**
     * The visit as far as the user may see it: notes, diagnoses and orders are for clinicians, vitals for triage too, charges for clinicians and billing. For everybody else
     * those parts are empty, whichever call returned the visit.
     */
    private VisitDto dto(Visit v) {
        var caller = CurrentUser.get();
        var clinical = caller.has("hms.clinical");
        var patient = store.find(Patient.class, v.getPatientId());
        var ward = v.getWardId() == null ? null : store.find(Ward.class, v.getWardId());
        var orders = store.list(ClinicalOrder.class, "select o from ClinicalOrder o where o.visitId = ?1 order by o.orderedAt", v.getId());
        var services = OrderService.servicesOf(store, orders);
        var charges = clinical || caller.has("hms.billing") ? store.list(Charge.class, "select c from Charge c where c.visitId = ?1 order by c.chargedOn, c.createdAt", v.getId()) : List.<Charge>of();
        var vitals = clinical || caller.has("hms.triage") ? store.list(Vitals.class, "select x from Vitals x where x.visitId = ?1 order by x.takenAt", v.getId()) : List.<Vitals>of();
        var notes = clinical ? store.list(ClinicalNote.class, "select n from ClinicalNote n where n.visitId = ?1 order by n.writtenAt", v.getId()) : List.<ClinicalNote>of();
        var diagnoses = clinical ? store.list(Diagnosis.class, "select d from Diagnosis d where d.visitId = ?1 order by d.isPrimary desc, d.icd10Code", v.getId()) : List.<Diagnosis>of();
        return new VisitDto(v.getVisitNo(), patient.getPatientNo(), patient.fullName(), v.getType(), v.getStage(), v.getPayerCode(), v.getMemberNo(), v.getPreAuthNo(), v.getBranch(), v.getStartedAt(),
            ward == null ? null : ward.getCode(), v.getBedNo(), v.getAdmittedAt(), v.getDischargedAt(), v.getClosedAt(), vitals.stream().map(VisitService::dto).toList(),
            notes.stream().map(n -> new NoteDto(n.getKind(), n.getText(), n.getWrittenBy(), n.getWrittenAt())).toList(),
            diagnoses.stream().map(d -> new DiagnosisDto(d.getIcd10Code(), d.getDescription(), d.isPrimary(), d.getDiagnosedBy())).toList(),
            orders.stream().filter(o -> clinical).map(o -> OrderService.dto(o, services.get(o.getServiceId()))).toList(),
            charges.stream().map(c -> new ChargeDto(c.getDescription(), c.getDepartment(), c.getQuantity(), c.getUnitPrice(), c.amount(), c.getPayerShare(), c.patientShare(), c.getChargedOn())).toList(),
            sum(charges.stream().map(Charge::amount)), sum(charges.stream().map(Charge::getPayerShare)), sum(charges.stream().map(Charge::patientShare)),
            (int) orders.stream().filter(o -> o.getStatus() == OrderStatus.Ordered || o.getStatus() == OrderStatus.Resulted).count());
    }

    private static VitalsDto dto(Vitals x) {
        return new VitalsDto(x.getTakenAt(), x.getTakenBy(), x.getTemperatureC(), x.getPulse(), x.getSystolic(), x.getDiastolic(), x.getRespiratoryRate(), x.getSpO2(), x.getWeightKg(),
            x.getHeightCm(), x.bmi());
    }
}
