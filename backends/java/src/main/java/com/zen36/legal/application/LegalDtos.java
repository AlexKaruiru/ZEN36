package com.zen36.legal.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.legal.domain.*;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). */
public final class LegalDtos {

    private LegalDtos() { }

    /** What the forms offer, for users who may see neither the ledger nor the user list. FeesAccountCode: booked to when a fee names none. */
    public record LegalChoicesDto(List<LegalChoiceDto> people, List<LegalChoiceDto> suppliers, List<LegalChoiceDto> expenseAccounts, List<LegalChoiceDto> taxCodes,
                           String feesAccountCode, String currencyCode) { }

    public record LegalChoiceDto(String code, String name) { }

    /** Also corrects a contract that still waits for approval. */
    public record CreateContractRequest(String title, String counterparty, String contractType, String owner, BigDecimal value, String currencyCode,
                           @NotNull LocalDate startDate, LocalDate endDate, int noticeDays, boolean autoRenew, Integer renewalTermMonths) { }

    /** NewEndDate null: extend by the contract's renewal term. */
    public record RenewContractRequest(LocalDate newEndDate, String note) { }

    public record TerminateContractRequest(@NotNull LocalDate terminatedOn, String reason) { }

    public record ContractRenewalDto(LocalDate previousEndDate, LocalDate newEndDate, String note, String createdBy, OffsetDateTime createdAt) { }

    public record ContractDto(UUID id, String number, String title, String counterparty, String contractType, String owner, BigDecimal value, String currencyCode, LocalDate startDate, LocalDate endDate,
                              int noticeDays, LocalDate noticeDate, boolean autoRenew, Integer renewalTermMonths, ContractState state, LocalDate terminatedOn, String terminationReason,
                              ApprovalStatus status, String createdBy, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, List<ContractRenewalDto> renewals) {
        static ContractDto of(LegalContract c, LocalDate today) {
            return new ContractDto(c.getId(), c.getNumber(), c.getTitle(), c.getCounterparty(), c.getContractType(), c.getOwner(), c.getValue(), c.getCurrencyCode(), c.getStartDate(), c.getEndDate(),
                c.getNoticeDays(), c.noticeDate(), c.isAutoRenew(), c.getRenewalTermMonths(), c.stateOn(today), c.getTerminatedOn(), c.getTerminationReason(), c.getStatus(),
                c.getMaker() == null ? c.getCreatedBy() : c.getMaker(), c.getVerifiedBy(), c.getVerifiedAt(), c.getVerifierRemarks(), c.getRenewals().stream()
                .map(r -> new ContractRenewalDto(r.getPreviousEndDate(), r.getNewEndDate(), r.getNote(), r.getCreatedBy(), r.getCreatedAt())).toList());
        }
    }

    /** Also replaces the details of an open case. */
    public record CreateCaseRequest(String title, String caseType, String forum, String courtReference, String opposingParty, @NotNull CaseRole ourRole, String counsel,
                           BigDecimal exposure, @NotNull LocalDate openedOn) { }

    public record AddCaseEventRequest(@NotNull LocalDate eventDate, String description, LocalDate nextActionOn, String nextAction) { }

    public record CloseCaseRequest(@NotNull LocalDate closedOn, String outcome) { }

    public record CaseEventDto(LocalDate eventDate, String description, LocalDate nextActionOn, String nextAction, String createdBy) { }

    public record CaseDto(UUID id, String number, String title, String caseType, String forum, String courtReference, String opposingParty, CaseRole ourRole, String counsel, BigDecimal exposure,
                          LocalDate openedOn, LocalDate closedOn, String outcome, BigDecimal feesTotal, List<CaseEventDto> events) {
        static CaseDto of(LegalCase c, BigDecimal fees) {
            return new CaseDto(c.getId(), c.getNumber(), c.getTitle(), c.getCaseType(), c.getForum(), c.getCourtReference(), c.getOpposingParty(), c.getOurRole(), c.getCounsel(), c.getExposure(),
                c.getOpenedOn(), c.getClosedOn(), c.getOutcome(), fees, c.getEvents().stream()
                .map(e -> new CaseEventDto(e.getEventDate(), e.getDescription(), e.getNextActionOn(), e.getNextAction(), e.getCreatedBy())).toList());
        }
    }

    public record CreateObligationRequest(String title, String authority, String owner, @NotNull ObligationFrequency frequency, @NotNull LocalDate firstDueDate) { }

    public record UpdateObligationRequest(String title, String authority, String owner, @NotNull ObligationFrequency frequency, @NotNull LocalDate nextDueDate) { }

    public record CompleteObligationRequest(@NotNull LocalDate completedOn, String note, String evidenceReference) { }

    public record ObligationCompletionDto(LocalDate dueDate, LocalDate completedOn, boolean late, String note, String evidenceReference, String createdBy) {
        static ObligationCompletionDto of(ObligationCompletion x) {
            return new ObligationCompletionDto(x.getDueDate(), x.getCompletedOn(), x.isLate(), x.getNote(), x.getEvidenceReference(), x.getCreatedBy());
        }
    }

    public record ObligationDto(UUID id, String number, String title, String authority, String owner, ObligationFrequency frequency, LocalDate nextDueDate, List<ObligationCompletionDto> completions) {
        static ObligationDto of(Obligation o) {
            return new ObligationDto(o.getId(), o.getNumber(), o.getTitle(), o.getAuthority(), o.getOwner(), o.getFrequency(), o.getNextDueDate(), o.getCompletions().stream()
                .map(c -> new ObligationCompletionDto(c.getDueDate(), c.getCompletedOn(), c.isLate(), c.getNote(), c.getEvidenceReference(), c.getCreatedBy())).toList());
        }
    }

    public record CreateLegalFeeRequest(UUID caseId, UUID contractId, String supplierCode, String supplierInvoiceNumber, @NotNull LocalDate invoiceDate, String description,
                           @NotNull BigDecimal amount, String expenseAccountCode, String taxCode) { }

    public record LegalFeeDto(UUID id, String number, UUID caseId, UUID contractId, String supplierCode, String supplierInvoiceNumber, LocalDate invoiceDate, String description, BigDecimal amount,
                              String expenseAccountCode, String taxCode, UUID billId, String billNumber, BigDecimal grossTotal) {
        static LegalFeeDto of(LegalFee f) {
            return new LegalFeeDto(f.getId(), f.getNumber(), f.getCaseId(), f.getContractId(), f.getSupplierCode(), f.getSupplierInvoiceNumber(), f.getInvoiceDate(), f.getDescription(), f.getAmount(),
                f.getExpenseAccountCode(), f.getTaxCode(), f.getBillId(), f.getBillNumber(), f.getGrossTotal());
        }
    }

    public enum ReminderKind { ContractNotice, Obligation, CaseAction }

    public record ReminderDto(ReminderKind kind, UUID id, String number, String title, LocalDate dueDate, boolean overdue, String detail) { }
}
