package com.zen36.legal.application;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.legal.application.LegalDtos.*;
import com.zen36.legal.domain.*;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Contracts register, cases, compliance obligations and what is due. */
@Service
@Transactional
public class LegalService {

    static final String SCHEMA = "legal";
    private static final int LONGEST_AHEAD = 366;
    private static final DateTimeFormatter DAY = DateTimeFormatter.ofPattern("dd MMM yyyy", Locale.ENGLISH);

    private final Store store;
    private final DocumentNumbers numbers;
    private final ApprovalPolicy approvals;
    private final Live<LegalOptions> options;

    LegalService(Store store, DocumentNumbers numbers, ApprovalPolicy approvals, Live<LegalOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.approvals = approvals;
        this.options = options;
    }

    private static LocalDate today() { return BusinessTime.today(); }

    static boolean seesContracts() { return CurrentUser.get().has("legal.contracts.view"); }

    static boolean seesCases() { return CurrentUser.get().has("legal.cases.view"); }

    // ---- Contracts

    @Transactional(readOnly = true)
    public List<ContractDto> contracts() { return LegalRegister.contracts(store).stream().map(c -> ContractDto.of(c, today())).toList(); }

    @Transactional(readOnly = true)
    public ContractDto contract(UUID id) { return ContractDto.of(found(store.find(LegalContract.class, id), LegalErrors.contractNotFound(id)), today()); }

    private static <T> T found(T record, Error missing) {
        if (record == null) {
            throw missing.toException();
        }
        return record;
    }

    private static LegalContract.Terms terms(CreateContractRequest r) {
        return new LegalContract.Terms(r.title(), r.counterparty(), r.contractType(), r.owner(), r.value(), r.currencyCode(), r.startDate(), r.endDate(), r.noticeDays(), r.autoRenew(), r.renewalTermMonths());
    }

    public ContractDto createContract(CreateContractRequest r) {
        var contract = new LegalContract(numbers.next(SCHEMA, "LC", "LC"), terms(r));
        approvals.apply(contract, LegalContract.RECORD_TYPE);
        store.add(contract);
        store.flush();
        return ContractDto.of(contract, today());
    }

    public ContractDto correctContract(UUID id, CreateContractRequest r) { return withContract(id, c -> c.correct(terms(r))); }

    public ContractDto approveContract(UUID id, ApprovalDecisionRequest r) { return withContract(id, c -> ApprovalDecisionRequest.approve(c, r)); }

    public ContractDto rejectContract(UUID id, ApprovalDecisionRequest r) { return withContract(id, c -> ApprovalDecisionRequest.reject(c, r)); }

    public ContractDto renewContract(UUID id, RenewContractRequest r) { return withContract(id, c -> c.renew(today(), r.newEndDate(), r.note())); }

    public ContractDto terminateContract(UUID id, TerminateContractRequest r) { return withContract(id, c -> c.terminate(today(), r.terminatedOn(), r.reason())); }

    private ContractDto withContract(UUID id, Consumer<LegalContract> work) {
        var contract = found(store.lock(LegalContract.class, id), LegalErrors.contractNotFound(id));
        work.accept(contract);
        store.flush();
        return ContractDto.of(contract, today());
    }

    // ---- Cases

    @Transactional(readOnly = true)
    public List<CaseDto> cases(boolean openOnly) {
        var fees = store.list(Object[].class, "select f.caseId, sum(f.amount) from LegalFee f where f.caseId is not null group by f.caseId").stream()
            .collect(Collectors.toMap(f -> (UUID) f[0], f -> (BigDecimal) f[1]));
        return LegalRegister.cases(store, openOnly).stream().map(c -> CaseDto.of(c, fees.getOrDefault(c.getId(), BigDecimal.ZERO))).toList();
    }

    @Transactional(readOnly = true)
    public CaseDto oneCase(UUID id) { return dto(found(store.find(LegalCase.class, id), LegalErrors.caseNotFound(id))); }

    private CaseDto dto(LegalCase c) {
        return CaseDto.of(c, store.list(BigDecimal.class, "select coalesce(sum(f.amount), 0) from LegalFee f where f.caseId = ?1", c.getId()).getFirst());
    }

    private static LegalCase.Details details(CreateCaseRequest r) {
        return new LegalCase.Details(r.title(), r.caseType(), r.forum(), r.courtReference(), r.opposingParty(), r.ourRole(), r.counsel(), r.exposure(), r.openedOn());
    }

    public CaseDto createCase(CreateCaseRequest r) {
        var created = new LegalCase(numbers.next(SCHEMA, "CASE", "CASE"), details(r));
        store.add(created);
        store.flush();
        return CaseDto.of(created, BigDecimal.ZERO);
    }

    public CaseDto updateCase(UUID id, CreateCaseRequest r) { return withCase(id, c -> c.change(details(r))); }

    public CaseDto addCaseEvent(UUID id, AddCaseEventRequest r) { return withCase(id, c -> c.addEvent(r.eventDate(), r.description(), r.nextActionOn(), r.nextAction())); }

    public CaseDto closeCase(UUID id, CloseCaseRequest r) { return withCase(id, c -> c.close(r.closedOn(), r.outcome())); }

    private CaseDto withCase(UUID id, Consumer<LegalCase> work) {
        var legalCase = found(store.lock(LegalCase.class, id), LegalErrors.caseNotFound(id));
        work.accept(legalCase);
        store.flush();
        return dto(legalCase);
    }

    // ---- Obligations

    @Transactional(readOnly = true)
    public List<ObligationDto> obligations() { return LegalRegister.obligations(store).stream().map(ObligationDto::of).toList(); }

    public ObligationDto createObligation(CreateObligationRequest r) {
        var created = new Obligation(numbers.next(SCHEMA, "OBL", "OBL"), new Obligation.Details(r.title(), r.authority(), r.owner(), r.frequency(), r.firstDueDate()));
        store.add(created);
        store.flush();
        return ObligationDto.of(created);
    }

    public ObligationDto updateObligation(UUID id, UpdateObligationRequest r) {
        return withObligation(id, o -> o.change(new Obligation.Details(r.title(), r.authority(), r.owner(), r.frequency(), r.nextDueDate())));
    }

    public ObligationDto completeObligation(UUID id, CompleteObligationRequest r) { return withObligation(id, o -> o.complete(r.completedOn(), r.note(), r.evidenceReference())); }

    private ObligationDto withObligation(UUID id, Consumer<Obligation> work) {
        var obligation = found(store.lock(Obligation.class, id), LegalErrors.obligationNotFound(id));
        work.accept(obligation);
        store.flush();
        return ObligationDto.of(obligation);
    }

    // ---- What is due

    /** Notice dates, due dates and next actions up to asOf + days, overdue included; each kind only for who may see such records. */
    @Transactional(readOnly = true)
    public List<ReminderDto> reminders(LocalDate asOf, Integer days) {
        var today = asOf == null ? today() : asOf;
        var last = today.plusDays(Math.clamp(days == null ? options.get().reminderDays() : days, 0, LONGEST_AHEAD));
        var due = new ArrayList<ReminderDto>();
        if (seesContracts()) {
            LegalRegister.contracts(store).stream().filter(c -> c.needsNotice(today)).forEach(c -> due.add(new ReminderDto(ReminderKind.ContractNotice, c.getId(), c.getNumber(), c.getTitle(),
                c.noticeDate(), c.noticeDate().isBefore(today), ending(c, today))));
        }
        LegalRegister.obligations(store).stream().filter(o -> o.getNextDueDate() != null).forEach(o -> due.add(new ReminderDto(ReminderKind.Obligation, o.getId(), o.getNumber(), o.getTitle(),
            o.getNextDueDate(), o.getNextDueDate().isBefore(today), o.getAuthority())));
        if (seesCases()) {
            LegalRegister.cases(store, true).stream().filter(c -> c.nextAction() != null).forEach(c -> due.add(new ReminderDto(ReminderKind.CaseAction, c.getId(), c.getNumber(), c.getTitle(),
                c.nextAction().getNextActionOn(), c.nextAction().getNextActionOn().isBefore(today), c.nextAction().getNextAction())));
        }
        return due.stream().filter(r -> !r.dueDate().isAfter(last)).sorted(Comparator.comparing(ReminderDto::dueDate).thenComparing(ReminderDto::number)).toList();
    }

    private static String ending(LegalContract c, LocalDate today) {
        var end = c.getEndDate().format(DAY);
        if (c.stateOn(today) == ContractState.Expired) {
            return "Ended " + end + " and renews by itself: record the renewal";
        }
        return c.isAutoRenew() ? "Renews automatically on " + end + " unless notice is given" : "Ends " + end;
    }
}
