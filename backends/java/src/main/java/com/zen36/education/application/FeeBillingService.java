package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.sum;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;

/**
 * Bills students what they owe for a term and were not charged yet: first the fees of the grade, later only what came since (a boarder now, takes transport). Every student is saved
 * alone, with the invoice, so it may stop halfway and run again; an invoice receivables has already is recorded, not raised twice.
 */
@Service
public class FeeBillingService {

    private final Store store;
    private final SchoolRecords records;
    private final OwnTransaction own;
    private final Receivables receivables;
    private final Live<EducationOptions> options;

    FeeBillingService(Store store, SchoolRecords records, OwnTransaction own, Receivables receivables, Live<EducationOptions> options) {
        this.store = store;
        this.records = records;
        this.own = own;
        this.receivables = receivables;
        this.options = options;
    }

    private record Enrolled(UUID studentId, String admissionNo) { }

    private record Run(Term term, List<Enrolled> students) { }

    public BillingRunDto bill(BillFeesRequest r) {
        if (!options.get().feesReady()) {
            throw EduErrors.FEES_NOT_CONFIGURED.toException();
        }
        var run = own.run(() -> start(r));
        var billed = new ArrayList<FeeBilling>();
        var skipped = 0;
        var failed = new ArrayList<BillingFailure>();
        for (var s : run.students()) {
            try {
                var billing = own.run(() -> billOne(run.term(), s.studentId()));
                if (billing == null) {
                    skipped++;
                } else {
                    billed.add(billing);
                }
            } catch (DomainException refused) {
                failed.add(new BillingFailure(s.admissionNo(), refused.error().code(), refused.error().message()));
            }
        }
        return new BillingRunDto(billed.size(), skipped, sum(billed.stream().map(FeeBilling::getAmount)), failed, sum(billed.stream().map(FeeBilling::getDiscount)));
    }

    private Run start(BillFeesRequest r) {
        var term = records.term(r.termCode());
        var only = clean(r.gradeCode()) == null ? null : records.grade(r.gradeCode());
        var grades = store.list(FeeStructure.class, "select f from FeeStructure f where f.termId = ?1", term.getId()).stream().map(FeeStructure::getGradeId)
            .filter(g -> only == null || g.equals(only.getId())).toList();
        if (grades.isEmpty()) {
            throw EduErrors.notFound("Fee structure", only == null ? term.getCode() : term.getCode() + " " + only.getCode()).toException();
        }
        var students = store.list(Student.class, "select s from Student s join Enrolment e on e.studentId = s.id join ClassStream c on c.id = e.streamId "
            + "where e.year = ?1 and s.status = ?2 and c.gradeId in ?3 order by s.admissionNo", term.getYear(), StudentStatus.Active, grades);
        return new Run(term, students.stream().map(s -> new Enrolled(s.getId(), s.getAdmissionNo())).toList());
    }

    /** Null when nothing is owed. */
    private FeeBilling billOne(Term term, UUID studentId) {
        var student = store.lock(Student.class, studentId);
        var structure = records.feesOf(term, records.streamOf(student, term.getYear()).getGradeId());
        var earlier = records.billings(term, student);
        var charged = earlier.stream().flatMap(b -> b.getItems().stream()).map(i -> code(i.getDescription())).collect(Collectors.toSet());
        var takes = records.optIns(term, student).stream().map(FeeOptIn::getItem).collect(Collectors.toSet());
        var boards = records.bedOf(student, term) != null;
        var owed = structure.getLines().stream().filter(l -> (boards || !l.isBoardersOnly()) && (!l.isOptional() || takes.contains(l.key())) && !charged.contains(l.key())).toList();
        if (owed.isEmpty() || earlier.stream().anyMatch(b -> b.getItems().isEmpty())) { // billed before the items were kept: everything was charged
            return null;
        }
        var grants = records.bursaries(term, student);
        var fees = FeeCalculator.apply(owed, sum(grants.stream().map(g -> orZero(g.getPercent()))),
            sum(grants.stream().map(g -> orZero(g.getAmount()))).subtract(sum(earlier.stream().map(FeeBilling::getFixedDiscount))));
        var billing = invoiced(term, student, earlier.size() + 1, fees, grants);
        store.add(billing);
        structure.markBilled();
        store.flush();
        return billing;
    }

    private FeeBilling invoiced(Term term, Student student, int sequence, FeeCalculator.Fees fees, List<Bursary> grants) {
        var lines = fees.lines().stream().filter(l -> l.charged().signum() > 0).map(l -> new Receivables.Line(l.description(), l.incomeAccountCode(), BigDecimal.ONE, l.charged(), null)).toList();
        if (lines.isEmpty()) {
            return new FeeBilling(term.getId(), student.getId(), sequence, "", BigDecimal.ZERO, fees);
        }
        var set = options.get();
        var customer = student.getCustomerCode();
        var reference = "FEES-" + term.getCode() + "-" + student.getAdmissionNo() + (sequence == 1 ? "" : "-" + sequence);
        receivables.ensureCustomer(customer, student.fullName(), set.currencyCode(), set.receivableAccountCode());
        var existing = receivables.findInvoice(customer, reference);
        if (existing != null) {
            return new FeeBilling(term.getId(), student.getId(), sequence, existing.number(), existing.grossTotal(), fees);
        }
        var description = term.getName() + " fees" + (sequence == 1 ? "" : " (additional)") + " - " + student.fullName() + " (" + student.getAdmissionNo() + ")"
            + (fees.discount().signum() > 0 ? "; bursary " + fees.discount().setScale(2, RoundingMode.HALF_UP).toPlainString() + " ("
                + grants.stream().map(Bursary::getName).collect(Collectors.joining(", ")) + ")" : "");
        var today = SchoolRecords.today();
        var made = receivables.createInvoice(new Receivables.CreateInvoiceCommand(customer, term.getStartDate().isBefore(today) ? today : term.getStartDate(), reference, description, lines, "edu"));
        return new FeeBilling(term.getId(), student.getId(), sequence, made.number(), made.grossTotal(), fees);
    }
}
