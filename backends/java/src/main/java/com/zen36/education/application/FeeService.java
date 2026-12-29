package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.education.application.SchoolRecords.sum;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.orZero;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.sharedkernel.Checks;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.Comparator;
import java.util.List;
import java.util.Set;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** What each grade pays in a term, what a student takes or gets off, and what was billed. */
@Service
@Transactional
public class FeeService {

    private static final BigDecimal MOST_INCREASE = BigDecimal.valueOf(1000);

    private final Store store;
    private final SchoolRecords records;

    FeeService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    @Transactional(readOnly = true)
    public FeeStructureDto getStructure(String termCode, String gradeCode) {
        var term = records.term(termCode);
        var grade = records.grade(gradeCode);
        return dto(found(records.feesOf(term, grade.getId()), "Fee structure", term.getCode() + " " + grade.getCode()), term, grade);
    }

    /** Of every grade. */
    @Transactional(readOnly = true)
    public List<FeeStructureDto> structures(String termCode) {
        var term = records.term(termCode);
        return structuresOf(term).map(f -> dto(f, term, store.find(Grade.class, f.getGradeId()))).toList();
    }

    private Stream<FeeStructure> structuresOf(Term term) {
        return store.list(FeeStructure.class, "select f from FeeStructure f join Grade g on g.id = f.gradeId where f.termId = ?1 order by g.level, g.id", term.getId()).stream();
    }

    public FeeStructureDto setStructure(SetFeeStructureRequest r) { return set(records.term(r.termCode()), records.grade(r.gradeCode()), r.lines()); }

    /** The same fees for every grade from one level to another; refused as a whole when one of them is billed. */
    public List<FeeStructureDto> setSlab(SetFeeSlabRequest r) {
        var term = records.term(r.termCode());
        var from = records.grade(r.fromGradeCode()).getLevel();
        var to = records.grade(r.toGradeCode()).getLevel();
        return store.list(Grade.class, "select g from Grade g where g.level between ?1 and ?2 order by g.level, g.id", Math.min(from, to), Math.max(from, to)).stream()
            .map(g -> set(term, g, r.lines())).toList();
    }

    private FeeStructureDto set(Term term, Grade grade, List<FeeLineInput> lines) {
        var wanted = orNone(lines).stream().map(l -> new FeeStructure.NewLine(l.description(), l.incomeAccountCode(), l.amount(), l.boardersOnly(), l.optional())).toList();
        var current = records.feesOf(term, grade.getId());
        var structure = current == null ? null : store.lock(FeeStructure.class, current.getId());
        if (structure == null) {
            structure = new FeeStructure(term.getId(), grade.getId(), wanted);
            store.add(structure);
        } else if (structure.isBilled()) {
            throw EduErrors.structureBilled(term.getCode(), grade.getCode()).toException();
        } else {
            structure.replace(wanted);
        }
        store.flushOr(EduErrors.exists("Fee structure", term.getCode() + " " + grade.getCode()));
        return dto(structure, term, grade);
    }

    /** A term's fees from another term's, raised by a percentage if wanted (to whole shillings). Grades that have fees in the new term already stay as they are. */
    public List<FeeStructureDto> copyStructures(CopyFeeStructuresRequest r) {
        var source = records.term(r.fromTermCode());
        var target = records.term(r.toTermCode());
        var increase = orZero(r.increasePercent());
        if (source == target || increase.compareTo(BigDecimal.valueOf(-100)) < 0 || increase.compareTo(MOST_INCREASE) > 0) {
            throw EduErrors.invalid("Copy fees: two different terms and an increase between -100% and 1000%.").toException();
        }
        var factor = BigDecimal.ONE.add(increase.movePointLeft(2));
        var have = structuresOf(target).map(FeeStructure::getGradeId).collect(Collectors.toSet());
        var copies = structuresOf(source).filter(f -> !have.contains(f.getGradeId())).map(f -> new FeeStructure(target.getId(), f.getGradeId(), f.getLines().stream()
            .map(l -> new FeeStructure.NewLine(l.getDescription(), l.getIncomeAccountCode(), l.getAmount().multiply(factor).setScale(0, RoundingMode.HALF_UP).max(BigDecimal.ONE), l.isBoardersOnly(),
                l.isOptional())).toList())).toList();
        copies.forEach(store::add);
        store.flushOr(EduErrors.exists("Fee structure", target.getCode()));
        return copies.stream().map(f -> dto(f, target, store.find(Grade.class, f.getGradeId()))).toList();
    }

    private static FeeStructureDto dto(FeeStructure f, Term t, Grade g) {
        return new FeeStructureDto(t.getCode(), g.getCode(), f.isBilled(), f.total(), f.getLines().stream()
            .sorted(Comparator.comparing(FeeLine::isOptional).thenComparing(FeeLine::isBoardersOnly).thenComparing(FeeLine::getAmount, Comparator.reverseOrder()).thenComparing(FeeLine::getDescription))
            .map(l -> new FeeLineInput(l.getDescription(), l.getIncomeAccountCode(), l.getAmount(), l.isBoardersOnly(), l.isOptional())).toList());
    }

    /** Every fee invoice of a term. */
    @Transactional(readOnly = true)
    public List<BilledStudentDto> billed(String termCode) {
        var term = records.term(termCode);
        var billings = store.list(FeeBilling.class, "select b from FeeBilling b join Student s on s.id = b.studentId where b.termId = ?1 order by s.admissionNo, b.sequence", term.getId());
        var students = records.among(Student.class, billings.stream().map(FeeBilling::getStudentId));
        var streams = records.all(ClassStream.class);
        var streamOf = records.enrolments(term.getYear()).stream().collect(Collectors.toMap(Enrolment::getStudentId, e -> streams.get(e.getStreamId())));
        return billings.stream().filter(b -> SchoolRecords.seen(streamOf.get(b.getStudentId()))).map(b -> {
            var student = students.get(b.getStudentId());
            var stream = streamOf.get(b.getStudentId());
            return new BilledStudentDto(student.getAdmissionNo(), student.fullName(), stream == null ? null : stream.getCode(), b.invoice(), b.getCreatedAt(), b.getAmount(), b.getDiscount());
        }).toList();
    }

    @Transactional(readOnly = true)
    public FeeOptionsDto getOptions(String termCode, String admissionNo) {
        var term = records.term(termCode);
        return options(term, records.visibleStudent(admissionNo));
    }

    /** Replaces what the student takes of the optional fees. What is billed already cannot be dropped: credit it in receivables. */
    public FeeOptionsDto setOptions(SetFeeOptionsRequest r) {
        var term = records.term(r.termCode());
        var student = store.lock(Student.class, records.visibleStudent(r.admissionNo()).getId());
        var optional = optional(term, student);
        var wanted = orNone(r.items()).stream().map(Checks::code).distinct().toList();
        wanted.stream().filter(w -> !optional.contains(w)).findFirst().ifPresent(unknown -> {
            throw EduErrors.invalid("'" + unknown + "' is not an optional fee item of the student's grade this term.").toException();
        });
        var billed = records.billings(term, student).stream().flatMap(b -> b.getItems().stream()).map(i -> code(i.getDescription())).collect(Collectors.toSet());
        var current = records.optIns(term, student);
        for (var dropped : current.stream().filter(c -> !wanted.contains(c.getItem())).toList()) {
            if (billed.contains(dropped.getItem())) {
                throw EduErrors.itemBilled(dropped.getItem(), student.getAdmissionNo()).toException();
            }
            store.remove(dropped);
        }
        var taken = current.stream().map(FeeOptIn::getItem).collect(Collectors.toSet());
        wanted.stream().filter(w -> !taken.contains(w)).forEach(w -> store.add(new FeeOptIn(term.getId(), student.getId(), w)));
        store.flush();
        return options(term, student);
    }

    private Set<String> optional(Term term, Student student) {
        var stream = records.streamOf(student, term.getYear());
        var fees = stream == null ? null : records.feesOf(term, stream.getGradeId());
        return fees == null ? Set.of() : fees.getLines().stream().filter(FeeLine::isOptional).map(FeeLine::key).collect(Collectors.toSet());
    }

    private FeeOptionsDto options(Term term, Student student) {
        return new FeeOptionsDto(term.getCode(), student.getAdmissionNo(), optional(term, student).stream().sorted().toList(), records.optIns(term, student).stream().map(FeeOptIn::getItem).toList());
    }

    @Transactional(readOnly = true)
    public List<BursaryDto> listBursaries(String termCode) {
        var term = records.term(termCode);
        var grants = store.list(Bursary.class, "select b from Bursary b where b.termId = ?1", term.getId());
        var students = records.among(Student.class, grants.stream().map(Bursary::getStudentId));
        return grants.stream().map(b -> dto(b, term, students.get(b.getStudentId()))).sorted(Comparator.comparing(BursaryDto::admissionNo).thenComparing(BursaryDto::name)).toList();
    }

    public BursaryDto addBursary(AddBursaryRequest r) {
        var term = records.term(r.termCode());
        var student = records.visibleStudent(r.admissionNo());
        var bursary = new Bursary(term.getId(), student.getId(), r.name(), r.percent(), r.amount());
        store.add(bursary);
        store.flushOr(EduErrors.exists("Bursary", r.name() + " for " + student.getAdmissionNo()));
        return dto(bursary, term, student);
    }

    /** For the invoices not raised yet. */
    public void removeBursary(String termCode, String admissionNo, String name) {
        var term = records.term(termCode);
        var student = records.visibleStudent(admissionNo);
        store.remove(found(records.bursaries(term, student).stream().filter(b -> code(b.getName()).equals(code(name))).findFirst().orElse(null), "Bursary",
            name + " for " + student.getAdmissionNo()));
        store.flush();
    }

    private static BursaryDto dto(Bursary b, Term t, Student s) { return new BursaryDto(t.getCode(), s.getAdmissionNo(), s.fullName(), b.getName(), b.getPercent(), b.getAmount()); }

    /** What the school billed; payments and the balance are in receivables, under the student's customer. */
    @Transactional(readOnly = true)
    public FeeStatementDto statement(String admissionNo) {
        var student = records.visibleStudent(admissionNo);
        var terms = records.all(Term.class);
        var billings = store.list(FeeBilling.class, "select b from FeeBilling b join Term t on t.id = b.termId where b.studentId = ?1 order by t.startDate, b.sequence", student.getId());
        return new FeeStatementDto(student.getAdmissionNo(), student.fullName(), student.getCustomerCode(), sum(billings.stream().map(FeeBilling::getAmount)),
            sum(billings.stream().map(FeeBilling::getDiscount)), billings.stream().map(b -> new StatementInvoiceDto(terms.get(b.getTermId()).getCode(), b.getSequence(), b.invoice(), b.getCreatedAt(),
                b.getAmount(), b.getDiscount(), b.getItems().stream().map(i -> new StatementItemDto(i.getDescription(), i.getCharged())).toList())).toList());
    }
}
