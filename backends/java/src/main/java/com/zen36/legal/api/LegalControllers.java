package com.zen36.legal.api;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.legal.application.*;
import com.zen36.legal.application.LegalDtos.*;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The legal routes of the contract. */
public final class LegalControllers {

    private LegalControllers() { }

    @RestController
    @RequestMapping("/api/v1/legal/choices")
    public static class LegalChoices {

        private final LegalFeeService fees;

        public LegalChoices(LegalFeeService fees) { this.fees = fees; }

        @GetMapping
        @RequirePermission({"legal.contracts.manage", "legal.cases.manage", "legal.obligations.manage", "legal.fees.create"})
        public LegalChoicesDto get() { return fees.choices(); }
    }

    @RestController
    @RequestMapping("/api/v1/legal/contracts")
    public static class Contracts {

        private final LegalService legal;

        public Contracts(LegalService legal) { this.legal = legal; }

        @GetMapping
        @RequirePermission("legal.contracts.view")
        public List<ContractDto> list() { return legal.contracts(); }

        @GetMapping("/{id}")
        @RequirePermission("legal.contracts.view")
        public ContractDto get(@PathVariable UUID id) { return legal.contract(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("legal.contracts.manage")
        public ContractDto create(@Valid @RequestBody CreateContractRequest request) { return legal.createContract(request); }

        /** Correct a contract that still waits for approval. */
        @PutMapping("/{id}")
        @RequirePermission("legal.contracts.manage")
        public ContractDto update(@PathVariable UUID id, @Valid @RequestBody CreateContractRequest request) { return legal.correctContract(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("legal.contracts.approve")
        public ContractDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return legal.approveContract(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("legal.contracts.approve")
        public ContractDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return legal.rejectContract(id, request); }

        /** Extend the end date (to newEndDate, or by the renewal term). Kept as renewal history. */
        @PostMapping("/{id}/renew")
        @RequirePermission("legal.contracts.manage")
        public ContractDto renew(@PathVariable UUID id, @Valid @RequestBody RenewContractRequest request) { return legal.renewContract(id, request); }

        @PostMapping("/{id}/terminate")
        @RequirePermission("legal.contracts.manage")
        public ContractDto terminate(@PathVariable UUID id, @Valid @RequestBody TerminateContractRequest request) { return legal.terminateContract(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/legal/cases")
    public static class Cases {

        private final LegalService legal;

        public Cases(LegalService legal) { this.legal = legal; }

        @GetMapping
        @RequirePermission("legal.cases.view")
        public List<CaseDto> list(@RequestParam(defaultValue = "false") boolean openOnly) { return legal.cases(openOnly); }

        @GetMapping("/{id}")
        @RequirePermission("legal.cases.view")
        public CaseDto get(@PathVariable UUID id) { return legal.oneCase(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("legal.cases.manage")
        public CaseDto create(@Valid @RequestBody CreateCaseRequest request) { return legal.createCase(request); }

        @PutMapping("/{id}")
        @RequirePermission("legal.cases.manage")
        public CaseDto update(@PathVariable UUID id, @Valid @RequestBody CreateCaseRequest request) { return legal.updateCase(id, request); }

        /** Record a hearing, filing or other step; nextActionOn shows in the reminders. */
        @PostMapping("/{id}/events")
        @RequirePermission("legal.cases.manage")
        public CaseDto addEvent(@PathVariable UUID id, @Valid @RequestBody AddCaseEventRequest request) { return legal.addCaseEvent(id, request); }

        @PostMapping("/{id}/close")
        @RequirePermission("legal.cases.manage")
        public CaseDto close(@PathVariable UUID id, @Valid @RequestBody CloseCaseRequest request) { return legal.closeCase(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/legal/obligations")
    public static class Obligations {

        private final LegalService legal;

        public Obligations(LegalService legal) { this.legal = legal; }

        @GetMapping
        @RequirePermission({"legal.contracts.view", "legal.obligations.manage"})
        public List<ObligationDto> list() { return legal.obligations(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("legal.obligations.manage")
        public ObligationDto create(@Valid @RequestBody CreateObligationRequest request) { return legal.createObligation(request); }

        @PutMapping("/{id}")
        @RequirePermission("legal.obligations.manage")
        public ObligationDto update(@PathVariable UUID id, @Valid @RequestBody UpdateObligationRequest request) { return legal.updateObligation(id, request); }

        /** Mark the current due date done; a recurring obligation moves to its next due date. */
        @PostMapping("/{id}/complete")
        @RequirePermission("legal.obligations.manage")
        public ObligationDto complete(@PathVariable UUID id, @Valid @RequestBody CompleteObligationRequest request) { return legal.completeObligation(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/legal")
    public static class LegalFees {

        private final LegalService legal;
        private final LegalFeeService fees;

        public LegalFees(LegalService legal, LegalFeeService fees) {
            this.legal = legal;
            this.fees = fees;
        }

        /** Fees of cases only for who may see cases, fees of contracts for who may see contracts. */
        @GetMapping("/fees")
        @RequirePermission({"legal.cases.view", "legal.contracts.view"})
        public List<LegalFeeDto> listFees(@RequestParam(required = false) UUID caseId, @RequestParam(required = false) UUID contractId) { return fees.list(caseId, contractId); }

        /** Book a lawyer's invoice for a case or contract as an AP bill (finance approves and pays it). */
        @PostMapping("/fees")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("legal.fees.create")
        public LegalFeeDto createFee(@Valid @RequestBody CreateLegalFeeRequest request) { return fees.create(request); }

        /** Contract notice dates, obligation due dates and case next actions up to asOf + days (overdue included). */
        @GetMapping("/reminders")
        @RequirePermission({"legal.contracts.view", "legal.cases.view", "legal.obligations.manage"})
        public List<ReminderDto> reminders(@RequestParam(required = false) LocalDate asOf, @RequestParam(required = false) Integer days) { return legal.reminders(asOf, days); }
    }
}
