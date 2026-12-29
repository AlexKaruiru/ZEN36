package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.startOf;
import static com.zen36.healthcare.application.HospitalRecords.sum;
import static com.zen36.healthcare.application.HospitalRecords.today;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.identity.contracts.Organisation;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.ledger.contracts.ChartOfAccounts;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What the hospital screens need besides the daily work: lists to choose from, visit history, who is in which bed, and billed visits. */
@Service
@Transactional(readOnly = true)
public class HospitalDeskService {

    private static final String CLINICAL = "hms.clinical";

    private final Store store;
    private final HospitalRecords records;
    private final UserDirectory users;
    private final Organisation organisation;
    private final ChartOfAccounts accounts;
    private final InventoryCatalog stock;
    private final Live<HealthcareOptions> options;

    HospitalDeskService(Store store, HospitalRecords records, UserDirectory users, Organisation organisation, ChartOfAccounts accounts, InventoryCatalog stock, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.users = users;
        this.organisation = organisation;
        this.accounts = accounts;
        this.stock = stock;
        this.options = options;
    }

    /** Each list only for who needs it. */
    public HospitalChoicesDto choices() {
        var set = options.get();
        var caller = CurrentUser.get();
        var setsUp = caller.has("hms.setup.manage");
        var books = caller.has("hms.appointments");
        var drugs = set.pharmacyWarehouseCode() != null && (setsUp || caller.has("hms.pharmacy") || caller.has(CLINICAL));
        return new HospitalChoicesDto(set.billingReady(), set.pharmacyReady(), set.currencyCode(),
            books ? users.activeUsers().stream().map(u -> new HospitalChoiceDto(u.userName(), u.displayName())).toList() : List.of(),
            setsUp || books || caller.has("hms.patients.manage")
                ? organisation.listUnits().stream().filter(u -> u.isActive() && !u.kind().equals("Department") && caller.seesUnit(u.code()))
                    .sorted(Comparator.comparing(Organisation.OrgUnitInfo::name)).map(u -> new HospitalChoiceDto(u.code(), u.name())).toList() : List.of(),
            setsUp ? accounts.activeAccounts().stream().filter(a -> a.type().equals("Income")).map(a -> new HospitalAccountDto(a.code(), a.name(), a.type())).toList() : List.of(),
            drugs ? stock.onHand(set.pharmacyWarehouseCode()).stream().map(i -> new HospitalItemDto(i.itemCode(), i.itemName(), i.unit(), i.quantity())).toList() : List.of());
    }

    /** The latest first. */
    public List<PatientVisitDto> visitsOf(String patientNo) {
        var patient = records.patient(patientNo);
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.patientId = ?1 order by v.startedAt desc", patient.getId()));
        var diagnoses = CurrentUser.get().has(CLINICAL)
            ? store.list(Diagnosis.class, "select d from Diagnosis d where d.visitId in ?1 and d.isPrimary = true", visits.stream().map(Visit::getId).toList()).stream()
                .collect(Collectors.toMap(Diagnosis::getVisitId, d -> d.getIcd10Code() + " " + d.getDescription())) : Map.<UUID, String>of();
        return visits.stream().map(v -> new PatientVisitDto(v.getVisitNo(), v.getType(), v.getStage(), v.getPayerCode(), v.getStartedAt(), v.getClosedAt(), diagnoses.get(v.getId()))).toList();
    }

    public List<InpatientDto> inpatients() {
        var visits = records.visible(records.inBeds());
        var wards = store.list(Ward.class, "select w from Ward w").stream().collect(Collectors.toMap(Ward::getId, w -> w));
        var patients = records.patientsOf(visits);
        var pending = records.pendingOrders(visits);
        return visits.stream().map(v -> {
            var p = patients.get(v.getPatientId());
            var ward = wards.get(v.getWardId());
            return new InpatientDto(v.getVisitNo(), p.getPatientNo(), p.fullName(), p.getGender(), ward.getCode(), ward.getName(), v.getBedNo(), v.getAdmittedAt(), v.bedDays(today()),
                pending.getOrDefault(v.getId(), 0L).intValue());
        }).sorted(Comparator.comparing(InpatientDto::wardName).thenComparing(i -> Ward.numberOf(i.bedNo()))).toList();
    }

    /** Visits closed from..to with what was charged; one without charges has no invoices. */
    public List<BilledVisitDto> billed(LocalDate from, LocalDate to) {
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.closedAt >= ?1 and v.closedAt < ?2 order by v.closedAt desc", startOf(from), startOf(to.plusDays(1))));
        var patients = records.patientsOf(visits);
        var invoices = store.list(VisitInvoice.class, "select i from VisitInvoice i where i.visitId in ?1", visits.stream().map(Visit::getId).toList());
        return visits.stream().map(v -> {
            var patient = patients.get(v.getPatientId());
            var own = amount(invoices, v, BillParty.Patient);
            var claim = amount(invoices, v, BillParty.Payer);
            return new BilledVisitDto(v.getVisitNo(), patient.getPatientNo(), patient.fullName(), v.getPayerCode(), v.getClosedAt(), own.add(claim), own, claim);
        }).toList();
    }

    private static BigDecimal amount(List<VisitInvoice> invoices, Visit v, BillParty party) {
        return sum(invoices.stream().filter(i -> i.getVisitId().equals(v.getId()) && i.getParty() == party && i.getRejectedOn() == null).map(VisitInvoice::getAmount));
    }
}
