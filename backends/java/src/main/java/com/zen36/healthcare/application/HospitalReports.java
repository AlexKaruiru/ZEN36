package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.startOf;
import static com.zen36.healthcare.application.HospitalRecords.sum;
import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.date;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.money;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.number;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.of;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportParameter;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.TreeMap;
import java.util.stream.Collectors;
import java.util.stream.IntStream;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Bed census, revenue by department, top diagnoses, claims and drug usage. */
@Component
@Transactional(readOnly = true)
class HospitalReports implements ReportSource {

    private static final String PERMISSION = "hms.reports.view";
    private static final int MOST_DIAGNOSES = 50;
    private static final ReportParameter FROM = needed("from", "From", ParameterType.Date);
    private static final ReportParameter TO = needed("to", "To", ParameterType.Date);
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("hms.census", "Bed census", "hms", PERMISSION, "Beds, patients in bed and occupancy per ward now.", List.of(),
            List.of(text("ward", "Ward"), text("name", "Name"), number("beds", "Beds"), number("occupied", "In bed"), number("free", "Free"), number("occupancy", "Occupancy %"))),
        new ReportDefinition("hms.revenue", "Revenue by department", "hms", PERMISSION, "Charges between two days per department, split between payers and patients.", List.of(FROM, TO),
            List.of(text("department", "Department"), money("charges", "Charges"), money("payer", "Payers"), money("patient", "Patients"), money("total", "Total"))),
        new ReportDefinition("hms.top_diagnoses", "Top diagnoses", "hms", PERMISSION, "Most frequent diagnoses (ICD-10) of visits started between two days.", List.of(FROM, TO),
            List.of(number("rank", "Rank"), text("code", "ICD-10"), text("description", "Description"), number("visits", "Visits"))),
        new ReportDefinition("hms.claims", "Claims", "hms", PERMISSION, "Payer invoices billed between two days, with status and batch.",
            List.of(FROM, TO, of("payer", "Payer", ParameterType.Text)),
            List.of(text("payer", "Payer"), text("visit", "Visit"), text("patient", "Patient"), text("member", "Member no"), text("preAuth", "Pre-auth"), text("invoice", "Invoice"),
                money("amount", "Amount"), date("billed", "Billed"), text("status", "Status"), text("batch", "Batch"))),
        new ReportDefinition("hms.drug_usage", "Drug usage", "hms", PERMISSION, "Drugs dispensed between two days.", List.of(FROM, TO),
            List.of(text("code", "Service"), text("item", "Item"), text("name", "Drug"), number("orders", "Dispensings"), number("quantity", "Quantity"))));

    private final Store store;
    private final HospitalRecords records;
    private final HospitalSetupService setup;
    private final HospitalBillingService billing;

    HospitalReports(Store store, HospitalRecords records, HospitalSetupService setup, HospitalBillingService billing) {
        this.store = store;
        this.records = records;
        this.setup = setup;
        this.billing = billing;
    }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        var from = args.date("from");
        var to = args.date("to");
        return switch (code) {
            case "hms.census" -> census(setup.listWards());
            case "hms.revenue" -> revenue(store.list(Charge.class, "select c from Charge c where c.chargedOn between ?1 and ?2", from, to));
            case "hms.top_diagnoses" -> topDiagnoses(from, to);
            case "hms.claims" -> claims(billing.claims(args.text("payer"), from, to, null));
            default -> drugUsage(from, to);
        };
    }

    private static ReportDataset census(List<WardDto> wards) {
        return ReportDataset.of(wards.stream().map(w -> row(w.code(), w.name(), w.bedCount(), w.occupied(), w.free(),
                BigDecimal.valueOf(100L * w.occupied()).divide(BigDecimal.valueOf(w.bedCount()), 1, RoundingMode.HALF_UP))))
            .withTotals(null, null, wards.stream().mapToInt(WardDto::bedCount).sum(), wards.stream().mapToInt(WardDto::occupied).sum(), wards.stream().mapToInt(WardDto::free).sum(), null);
    }

    private static ReportDataset revenue(List<Charge> charges) {
        return ReportDataset.of(charges.stream().collect(Collectors.groupingBy(Charge::getDepartment, TreeMap::new, Collectors.toList())).entrySet().stream()
            .map(e -> revenueRow(e.getKey().name(), e.getValue()))).withTotals(revenueRow(null, charges).toArray());
    }

    private static List<Object> revenueRow(String name, List<Charge> charges) {
        return row(name, charges.size(), sum(charges.stream().map(Charge::getPayerShare)), sum(charges.stream().map(Charge::patientShare)), sum(charges.stream().map(Charge::amount)));
    }

    private ReportDataset topDiagnoses(LocalDate from, LocalDate to) {
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.startedAt >= ?1 and v.startedAt < ?2", startOf(from), startOf(to.plusDays(1))));
        var perCode = store.list(Diagnosis.class, "select d from Diagnosis d where d.visitId in ?1 order by d.createdAt", visits.stream().map(Visit::getId).toList()).stream()
            .collect(Collectors.groupingBy(Diagnosis::getIcd10Code, TreeMap::new, Collectors.toList())); // a visit has a code once
        var top = perCode.entrySet().stream().sorted(Comparator.comparing(e -> -e.getValue().size())).limit(MOST_DIAGNOSES).toList();
        return ReportDataset.of(IntStream.range(0, top.size()).mapToObj(i -> row(i + 1, top.get(i).getKey(), top.get(i).getValue().getFirst().getDescription(), top.get(i).getValue().size())));
    }

    private static ReportDataset claims(List<ClaimDto> claims) {
        return ReportDataset.of(claims.stream().map(c -> row(c.payerCode(), c.visitNo(), c.patientName(), c.memberNo(), c.preAuthNo(), c.invoiceNumber(), c.amount(), c.billedOn(), c.status().name(),
            c.batch()))).withTotals(null, null, null, null, null, null, sum(claims.stream().map(ClaimDto::amount)), null, null, null);
    }

    private ReportDataset drugUsage(LocalDate from, LocalDate to) {
        var dispensed = store.list(ClinicalOrder.class, "select o from ClinicalOrder o where o.status = ?1 and o.resultAt >= ?2 and o.resultAt < ?3 order by o.resultAt", OrderStatus.Dispensed,
            startOf(from), startOf(to.plusDays(1)));
        var drugs = OrderService.servicesOf(store, dispensed);
        return ReportDataset.of(dispensed.stream().collect(Collectors.groupingBy(ClinicalOrder::getServiceId, LinkedHashMap::new, Collectors.toList())).entrySet().stream().map(e -> {
            var drug = drugs.get(e.getKey());
            return row(drug.getCode(), drug.getItemCode(), drug.getName(), e.getValue().size(), sum(e.getValue().stream().map(ClinicalOrder::getQuantity)));
        }).sorted(Comparator.comparing((List<Object> r) -> (BigDecimal) r.getLast()).reversed()));
    }
}
