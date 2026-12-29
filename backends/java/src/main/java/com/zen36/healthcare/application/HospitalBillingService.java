package com.zen36.healthcare.application;

import static com.zen36.healthcare.application.HospitalRecords.now;
import static com.zen36.healthcare.application.HospitalRecords.sum;
import static com.zen36.healthcare.application.HospitalRecords.today;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.healthcare.application.HospitalDtos.*;
import com.zen36.healthcare.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.Receivables;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.YearMonth;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Bills of visits into receivables, and the claims to payers. */
@Service
@Transactional
public class HospitalBillingService {

    /** Lines of the invoice add up what has the same text and account. */
    private record LineKey(String description, String account) { }

    private final Store store;
    private final HospitalRecords records;
    private final Receivables receivables;
    private final Live<HealthcareOptions> options;

    HospitalBillingService(Store store, HospitalRecords records, Receivables receivables, Live<HealthcareOptions> options) {
        this.store = store;
        this.records = records;
        this.receivables = receivables;
        this.options = options;
    }

    private List<Charge> chargesOf(Visit v) { return store.list(Charge.class, "select c from Charge c where c.visitId = ?1 order by c.createdAt", v.getId()); }

    /**
     * Bills the visit and closes it: the patient's share to the patient's customer ("HMS-visitno"), the payer's share to the payer's ("HMS-visitno-C", a pending claim). Inpatients
     * must be discharged first; a payer requiring pre-authorisation needs the number on the visit. An invoice that is there already, by its reference, is not raised again.
     */
    public BillDto bill(String visitNo) {
        if (!options.get().billingReady()) {
            throw HmsErrors.BILLING_NOT_CONFIGURED.toException();
        }
        var visit = records.lockedOpenVisit(visitNo);
        if (visit.inBed()) {
            throw HmsErrors.rule("in_bed", "Discharge the patient of visit " + visit.getVisitNo() + " before billing (bed days are charged on discharge).").toException();
        }
        var charges = chargesOf(visit);
        var payer = records.payer(visit.getPayerCode());
        if (payer.isRequiresPreAuth() && visit.getPreAuthNo() == null && charges.stream().anyMatch(c -> c.getPayerShare().signum() > 0)) {
            throw HmsErrors.rule("pre_auth_required", payer.getName() + " needs a pre-authorisation number on visit " + visit.getVisitNo() + ".").toException();
        }
        var patient = store.find(Patient.class, visit.getPatientId());
        var all = invoicesOf(visit);
        var standing = all.stream().filter(i -> i.getRejectedOn() == null).toList();
        for (var i : standing) {
            // Only possible after a reopening: the other party's invoice was not rejected and stays as it is.
            if (sum(charges.stream().map(c -> c.shareOf(i.getParty()))).compareTo(i.getAmount()) != 0) {
                throw HmsErrors.rule("invoice_stands", "Invoice " + i.getInvoiceNumber() + " of " + i.getAmount().setScale(2, RoundingMode.HALF_UP)
                    + " stands, so the charges for that party cannot change: reject it or credit it first.").toException();
            }
        }
        var billed = standing.stream().map(VisitInvoice::getParty).collect(Collectors.toSet());
        for (var party : BillParty.values()) {
            var lines = linesOf(charges, party);
            if (!lines.isEmpty() && !billed.contains(party)) {
                store.add(invoice(visit, patient, payer, party, lines, reference(visit, party, all)));
            }
        }
        store.flush();
        visit.close(now());
        store.flush();
        return dto(visit, charges);
    }

    private static List<Receivables.Line> linesOf(List<Charge> charges, BillParty party) {
        return charges.stream().filter(c -> c.shareOf(party).signum() > 0)
            .collect(Collectors.groupingBy(c -> new LineKey(c.getDescription(), c.getIncomeAccountCode()), LinkedHashMap::new, Collectors.toList())).entrySet().stream()
            .map(e -> new Receivables.Line(e.getKey().description(), e.getKey().account(), BigDecimal.ONE, sum(e.getValue().stream().map(c -> c.shareOf(party))), null)).toList();
    }

    private VisitInvoice invoice(Visit visit, Patient patient, Payer payer, BillParty party, List<Receivables.Line> lines, String reference) {
        var set = options.get();
        var claim = party == BillParty.Payer;
        var customer = customerOf(party, patient, payer.getCode());
        receivables.ensureCustomer(customer, claim ? payer.getName() : patient.fullName(), set.currencyCode(), set.receivableAccountCode());
        var earlier = receivables.findInvoice(customer, reference);
        if (earlier != null) {
            return new VisitInvoice(visit.getId(), party, payer.getCode(), earlier.number(), earlier.grossTotal(), today());
        }
        var description = claim
            ? "Claim: visit " + visit.getVisitNo() + " - " + patient.fullName() + ", member " + visit.getMemberNo() + (visit.getPreAuthNo() == null ? "" : ", pre-auth " + visit.getPreAuthNo())
            : "Visit " + visit.getVisitNo() + " - " + patient.fullName() + " (" + patient.getPatientNo() + ")";
        var made = receivables.createInvoice(new Receivables.CreateInvoiceCommand(customer, today(), reference, description, lines, "hms"));
        return new VisitInvoice(visit.getId(), party, payer.getCode(), made.number(), made.grossTotal(), today());
    }

    /**
     * Opens a billed visit again when finance rejected an invoice of it. The rejected invoice stays on record; the next bill gets a new reference ("HMS-visitno-2"). An invoice
     * that was not rejected stands and is not raised again.
     */
    public BillDto reopen(String visitNo) {
        var visit = store.lock(Visit.class, records.visit(visitNo).getId());
        var all = invoicesOf(visit);
        var rejected = all.stream().filter(i -> i.getRejectedOn() == null && state(i, visit, all) == InvoiceState.Rejected).toList();
        if (visit.isOpen() || rejected.isEmpty()) {
            throw HmsErrors.rule("nothing_rejected", "Visit " + visit.getVisitNo() + " can be opened again only when it is billed and an invoice of it was rejected.").toException();
        }
        var other = HmsErrors.rule("open_visit", "The patient of visit " + visit.getVisitNo() + " has another open visit: bill that one first.");
        if (!store.list(Visit.class, "select v from Visit v where v.patientId = ?1 and v.closedAt is null", visit.getPatientId()).isEmpty()) {
            throw other.toException();
        }
        rejected.forEach(i -> i.reject(today()));
        visit.reopen();
        store.flushOr(other);
        return dto(visit, chargesOf(visit));
    }

    private String customerOf(BillParty party, Patient patient, String payerCode) { return party == BillParty.Patient ? patient.getCustomerCode() : options.get().payerPrefix() + payerCode; }

    /** The reference of the party's standing invoice, or of its next one: each rejected one before it counts. */
    private static String reference(Visit visit, BillParty party, List<VisitInvoice> all) {
        var times = all.stream().filter(i -> i.getParty() == party && i.getRejectedOn() != null).count() + 1;
        return "HMS-" + visit.getVisitNo() + (party == BillParty.Payer ? "-C" : "") + (times == 1 ? "" : "-" + times);
    }

    private InvoiceState state(VisitInvoice i, Visit visit, List<VisitInvoice> all) {
        if (i.getRejectedOn() != null) {
            return InvoiceState.Rejected;
        }
        var found = receivables.findInvoice(customerOf(i.getParty(), store.find(Patient.class, visit.getPatientId()), i.getPayerCode()), reference(visit, i.getParty(), all));
        return found == null ? InvoiceState.Waiting : found.rejected() ? InvoiceState.Rejected : found.posted() ? InvoiceState.Approved : InvoiceState.Waiting;
    }

    private List<VisitInvoice> invoicesOf(Visit v) { return store.list(VisitInvoice.class, "select i from VisitInvoice i where i.visitId = ?1 order by i.party, i.invoiceNumber", v.getId()); }

    @Transactional(readOnly = true)
    public BillDto get(String visitNo) {
        var visit = records.visit(visitNo);
        return dto(visit, chargesOf(visit));
    }

    private BillDto dto(Visit v, List<Charge> charges) {
        var all = invoicesOf(v);
        return new BillDto(v.getVisitNo(), sum(charges.stream().map(Charge::amount)), sum(charges.stream().map(Charge::getPayerShare)), sum(charges.stream().map(Charge::patientShare)),
            all.stream().map(i -> new VisitInvoiceDto(i.getParty(), i.getPayerCode(), i.getInvoiceNumber(), i.getAmount(), i.getBilledOn(), i.getClaimStatus(), i.getClaimBatch(),
                state(i, v, all))).toList());
    }

    // ---- Claims: the invoices to payers

    /** Those billed from..to, for one payer or all, optionally by status. */
    @Transactional(readOnly = true)
    public List<ClaimDto> claims(String payerCode, LocalDate from, LocalDate to, ClaimStatus status) {
        var payer = clean(payerCode) == null ? null : code(payerCode);
        var found = store.list(VisitInvoice.class, "select i from VisitInvoice i where i.party = ?1 and i.rejectedOn is null and i.billedOn between ?2 and ?3 order by i.payerCode, i.billedOn, i.createdAt", BillParty.Payer,
            from, to).stream().filter(i -> (payer == null || i.getPayerCode().equals(payer)) && (status == null || i.getClaimStatus() == status)).toList();
        var visits = records.visible(store.list(Visit.class, "select v from Visit v where v.id in ?1", found.stream().map(VisitInvoice::getVisitId).distinct().toList())).stream()
            .collect(Collectors.toMap(Visit::getId, v -> v));
        var patients = records.patientsOf(visits.values());
        return found.stream().filter(c -> visits.containsKey(c.getVisitId())).map(c -> {
            var v = visits.get(c.getVisitId());
            var p = patients.get(v.getPatientId());
            return new ClaimDto(c.getPayerCode(), v.getVisitNo(), p.getPatientNo(), p.fullName(), v.getMemberNo(), v.getPreAuthNo(), c.getInvoiceNumber(), c.getAmount(), c.getBilledOn(),
                c.getClaimStatus(), c.getClaimBatch(), c.getSubmittedOn());
        }).toList();
    }

    /** Marks the payer's pending claims billed in the month as submitted under one batch reference. */
    public ClaimSubmissionDto submitClaims(SubmitClaimsRequest r) {
        if (r.month() < 1 || r.month() > 12 || r.year() < 2000 || r.year() > 2100 || unfit(r.batch(), 50)) {
            throw HmsErrors.invalid("Claims: payer, year, month 1-12 and a batch reference up to 50 characters.").toException();
        }
        var payer = code(r.payerCode());
        var month = YearMonth.of(r.year(), r.month());
        var pending = store.lockList(VisitInvoice.class, "select i from VisitInvoice i where i.party = ?1 and i.payerCode = ?2 and i.claimStatus = ?3 and i.rejectedOn is null and i.billedOn between ?4 and ?5",
            BillParty.Payer, payer, ClaimStatus.Pending, month.atDay(1), month.atEndOfMonth());
        if (pending.isEmpty()) {
            throw HmsErrors.notFound("Pending claims", payer + " " + month).toException();
        }
        pending.forEach(i -> i.submit(r.batch().strip(), today()));
        store.flush();
        return new ClaimSubmissionDto(r.batch().strip(), pending.size(), sum(pending.stream().map(VisitInvoice::getAmount)));
    }
}
