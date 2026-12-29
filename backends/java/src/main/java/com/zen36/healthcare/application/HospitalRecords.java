package com.zen36.healthcare.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Collection;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;

/** What every hospital service looks up. Visits, wards and appointments of a branch that is not the user's are not found. */
@Component
class HospitalRecords {

    private final Store store;

    HospitalRecords(Store store) { this.store = store; }

    static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    static LocalDate today() { return BusinessTime.today(); }

    static OffsetDateTime startOf(LocalDate day) { return BusinessTime.startOf(day); }

    static BigDecimal sum(Stream<BigDecimal> amounts) { return amounts.reduce(BigDecimal.ZERO, BigDecimal::add); }

    static <T> T found(T record, String what, String key) {
        if (record == null) {
            throw HmsErrors.notFound(what, key).toException();
        }
        return record;
    }

    /** Null when missing, as the next two. */
    Payer payer(String code) { return store.byCode(Payer.class, code(code)); }

    MedicalService service(String code) { return store.byCode(MedicalService.class, code(code)); }

    Patient findPatient(String no) { return store.first(Patient.class, "select p from Patient p where p.patientNo = ?1", code(no)); }

    Patient patient(String no) { return found(findPatient(no), "Patient", no); }

    /** For a change: two at once wait for each other. */
    Patient lockedPatient(String no) { return store.lock(Patient.class, patient(no).getId()); }

    /** Null without one. */
    Visit openVisitOf(Patient p) { return store.first(Visit.class, "select v from Visit v where v.patientId = ?1 and v.closedAt is null", p.getId()); }

    private Visit seen(Visit v) { return v != null && CurrentUser.get().seesUnit(v.getBranch()) ? v : null; }

    /** Null when missing. */
    Visit findVisit(String no) { return seen(store.first(Visit.class, "select v from Visit v where v.visitNo = ?1", code(no))); }

    Visit visit(String no) { return found(findVisit(no), "Visit", no); }

    /** For a change. */
    Visit lockedVisit(String no) { return store.lock(Visit.class, visit(no).getId()); }

    Visit lockedOpenVisit(String no) { return open(lockedVisit(no)); }

    private static Visit open(Visit v) {
        if (!v.isOpen()) {
            throw HmsErrors.visitClosed(v.getVisitNo()).toException();
        }
        return v;
    }

    /** The visit of an order, locked and open. */
    Visit lockedVisitOf(UUID orderId) {
        var order = store.find(ClinicalOrder.class, orderId);
        var visit = order == null ? null : seen(store.lock(Visit.class, order.getVisitId()));
        return open(found(visit, "Order", orderId.toString()));
    }

    /** Every open visit with somebody in a bed. */
    List<Visit> inBeds() { return store.list(Visit.class, "select v from Visit v where v.admittedAt is not null and v.dischargedAt is null"); }

    List<Visit> visible(List<Visit> visits) {
        var caller = CurrentUser.get();
        return visits.stream().filter(v -> caller.seesUnit(v.getBranch())).toList();
    }

    Map<UUID, Patient> patientsOf(Collection<Visit> visits) { return patients(visits.stream().map(Visit::getPatientId)); }

    Map<UUID, Patient> patients(Stream<UUID> ids) {
        return store.list(Patient.class, "select p from Patient p where p.id in ?1", ids.distinct().toList()).stream().collect(Collectors.toMap(Patient::getId, p -> p));
    }

    /** Orders not finished yet, per visit. */
    Map<UUID, Long> pendingOrders(Collection<Visit> visits) {
        return store.list(ClinicalOrder.class, "select o from ClinicalOrder o where o.visitId in ?1 and o.status in ?2", visits.stream().map(Visit::getId).toList(),
            List.of(OrderStatus.Ordered, OrderStatus.Resulted)).stream().collect(Collectors.groupingBy(ClinicalOrder::getVisitId, Collectors.counting()));
    }

    /** Charges the service at the terms of the payer of the visit. */
    void charge(Visit visit, MedicalService service, UUID orderId, BigDecimal quantity) {
        store.add(new Charge(visit, service, orderId, quantity, service.termsFor(payer(visit.getPayerCode()), quantity), today()));
    }
}
